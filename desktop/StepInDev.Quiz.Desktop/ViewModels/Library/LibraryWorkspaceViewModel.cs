using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class LibraryWorkspaceViewModel : ViewModelBase
{
    private static readonly StringComparer TitleComparer = StringComparer.CurrentCultureIgnoreCase;

    private bool _suppressTreePaneWidthSave;
    private bool _suppressCollapsedFolderSave;
    private HashSet<Guid> _collapsedFolderIds = [];
    private readonly DebounceGate _treePaneWidthSave = new();

    protected LibraryWorkspaceViewModel(MainViewModel shell)
    {
        Shell = shell;
    }

    protected MainViewModel Shell { get; }

    protected bool SuppressSelectionHandler { get; set; }

    public ObservableCollection<ViewModelBase> TreeRoots { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectedCommand))]
    public partial ViewModelBase? SelectedNode { get; set; }

    public IReadOnlyList<ViewModelBase> SelectedNodes { get; private set; } = [];

    public bool IsSingleFolderSelected => GetSingleSelectedFolder() is not null;

    public bool IsSingleItemSelected => GetSingleSelectedItem() is not null;

    [ObservableProperty]
    public partial double TreePaneWidth { get; set; } = UiPreferences.DefaultTreePaneWidth;

    protected abstract string ItemKindSingular { get; }

    protected abstract string ItemKindPlural { get; }

    protected abstract Guid? OpenedItemId { get; }

    public void SetSelectedNodes(IReadOnlyList<ViewModelBase> nodes)
    {
        SelectedNodes = nodes ?? [];
        NotifySelectionDependentCommandsChanged();
        DeleteSelectedCommand.NotifyCanExecuteChanged();
    }

    public Guid? GetTargetFolderId() => ResolveTargetFolderId();

    public (IReadOnlyList<Guid> FolderIds, IReadOnlyList<Guid> ItemIds) GetDeleteSet() =>
        ResolveDeleteSet();

    public void UpdateItemTitleAndReorder(Guid itemId, string title)
    {
        var node = FindItemNode(itemId);
        if (node is null)
        {
            return;
        }

        node.UpdateTitle(title);
        ReorderItemNode(node);
    }

    public async Task LoadAsync()
    {
        try
        {
            await LoadWorkspacePreferencesAsync();
            await RebuildTreeAsync(selectItemId: OpenedItemId);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    public void NotifySuccess(string message) =>
        Shell.Notifier.Show(message, NotificationType.Success);

    public void NotifyWarning(string message) =>
        Shell.Notifier.Show(message, NotificationType.Warning);

    public void NotifyError(string message) =>
        Shell.Notifier.Show(message, NotificationType.Error);

    public void NotifyCaughtError(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        if (ex is QuizSaveException)
        {
            return;
        }

        NotifyError(ExceptionText.Format(ex));
    }

    public abstract Task EnsureCurrentSavedAsync();

    public async Task MoveItemByDragAsync(Guid itemId, Guid? folderId)
    {
        var itemNode = FindItemNode(itemId);
        if (itemNode is null || itemNode.FolderId == folderId)
        {
            return;
        }

        try
        {
            await EnsureCurrentSavedAsync();
            await MoveItemCoreAsync(itemId, folderId);
            await RebuildTreeAsync(selectItemId: itemId, expandSelectedParent: true);
            if (OpenedItemId != itemId)
            {
                await OpenItemAsync(itemId);
            }
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    protected abstract Task<IReadOnlyList<(Guid Id, string Name)>> ListFoldersAsync();

    protected abstract Task<IReadOnlyList<LibraryItemNodeViewModel>> ListItemNodesAsync();

    protected abstract Task MoveItemCoreAsync(Guid itemId, Guid? folderId);

    protected abstract Task<Guid> CreateFolderCoreAsync(string name);

    protected abstract Task RenameFolderCoreAsync(Guid folderId, string name);

    protected abstract Task DeleteFolderCoreAsync(Guid folderId);

    protected abstract Task DeleteItemCoreAsync(Guid itemId);

    protected abstract Task OpenItemAsync(Guid itemId);

    protected abstract void ClearOpenedItem();

    protected abstract IReadOnlyList<Guid> ReadCollapsedFolderIds(UiPreferences preferences);

    protected abstract UiPreferences WithCollapsedFolderIds(UiPreferences current, IReadOnlyList<Guid> ids);

    protected virtual void OnItemsDeleted(IReadOnlyList<Guid> itemIds, IReadOnlyList<Guid> folderIds)
    {
    }

    protected virtual void NotifySelectionDependentCommandsChanged()
    {
        OnPropertyChanged(nameof(IsSingleFolderSelected));
        OnPropertyChanged(nameof(IsSingleItemSelected));
        RenameFolderCommand.NotifyCanExecuteChanged();
    }

    private async Task LoadWorkspacePreferencesAsync()
    {
        var preferences = (await Shell.Services.For<IUiPreferencesStore>().UseAsync(store => store.Load()))
            .Normalized();
        _suppressTreePaneWidthSave = true;
        try
        {
            TreePaneWidth = preferences.TreePaneWidth;
        }
        finally
        {
            _suppressTreePaneWidthSave = false;
        }

        _collapsedFolderIds = [.. ReadCollapsedFolderIds(preferences)];
    }

    partial void OnTreePaneWidthChanged(double value)
    {
        if (_suppressTreePaneWidthSave)
        {
            return;
        }

        var normalized = new UiPreferences(value).Normalized().TreePaneWidth;
        if (Math.Abs(normalized - value) > 0.01)
        {
            TreePaneWidth = normalized;
            return;
        }

        _ = PersistTreePaneWidthAsync(normalized);
    }

    private async Task PersistTreePaneWidthAsync(double width)
    {
        try
        {
            await _treePaneWidthSave.RunAsync(async cancellationToken =>
            {
                await Task.Delay(300, cancellationToken);
                await Shell.Services.For<IUiPreferencesStore>().UseAsync(store =>
                    store.Update(current => current with { TreePaneWidth = width }, cancellationToken));
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    partial void OnSelectedNodeChanged(ViewModelBase? value)
    {
        NotifySelectionDependentCommandsChanged();
        DeleteSelectedCommand.NotifyCanExecuteChanged();

        if (SuppressSelectionHandler)
        {
            return;
        }

        _ = HandleSelectionChangedAsync(value);
    }

    private async Task HandleSelectionChangedAsync(ViewModelBase? value)
    {
        try
        {
            if (value is LibraryItemNodeViewModel itemNode)
            {
                if (OpenedItemId == itemNode.Id)
                {
                    return;
                }

                await EnsureCurrentSavedAsync();
                if (!IsSelectedItem(itemNode.Id))
                {
                    return;
                }

                await OpenItemAsync(itemNode.Id);
                return;
            }

            if (OpenedItemId is not null)
            {
                await EnsureCurrentSavedAsync();
            }
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
            RestoreSelectionToOpenedItem();
        }
    }

    protected bool IsSelectedItem(Guid itemId) =>
        SelectedNode is LibraryItemNodeViewModel item && item.Id == itemId;

    private void RestoreSelectionToOpenedItem()
    {
        if (OpenedItemId is not Guid openId)
        {
            return;
        }

        var node = FindItemNode(openId);
        if (node is null || ReferenceEquals(SelectedNode, node))
        {
            return;
        }

        SuppressSelectionHandler = true;
        try
        {
            SelectedNode = node;
            SetSelectedNodes([node]);
        }
        finally
        {
            SuppressSelectionHandler = false;
        }
    }

    private void ReorderItemNode(LibraryItemNodeViewModel node)
    {
        if (node.FolderId is Guid folderId)
        {
            var folder = FindFolderNode(folderId);
            if (folder is null)
            {
                return;
            }

            ReorderInItemList(folder.Items, node);
            return;
        }

        var oldIndex = TreeRoots.IndexOf(node);
        if (oldIndex < 0)
        {
            return;
        }

        var folderCount = TreeRoots.OfType<LibraryFolderNodeViewModel>().Count();
        var before = TreeRoots
            .OfType<LibraryItemNodeViewModel>()
            .Count(other => !ReferenceEquals(other, node) && CompareItemNodes(other, node) < 0);
        var newIndex = folderCount + before;
        if (newIndex == oldIndex)
        {
            return;
        }

        // Avalonia TreeView can clear SelectedItem when the selected node is moved
        // (avaloniaui/avalonia#16279); suppress save-on-deselect and reselect the same instance.
        MoveKeepingItemSelection(() => TreeRoots.Move(oldIndex, newIndex), node);
    }

    private void ReorderInItemList(
        ObservableCollection<LibraryItemNodeViewModel> items,
        LibraryItemNodeViewModel node)
    {
        var oldIndex = items.IndexOf(node);
        if (oldIndex < 0)
        {
            return;
        }

        var before = items.Count(
            other => !ReferenceEquals(other, node) && CompareItemNodes(other, node) < 0);
        if (before == oldIndex)
        {
            return;
        }

        MoveKeepingItemSelection(() => items.Move(oldIndex, before), node);
    }

    private void MoveKeepingItemSelection(Action move, LibraryItemNodeViewModel node)
    {
        SuppressSelectionHandler = true;
        try
        {
            move();
            SelectedNode = node;
            SetSelectedNodes([node]);
        }
        finally
        {
            SuppressSelectionHandler = false;
        }
    }

    private static int CompareItemNodes(LibraryItemNodeViewModel left, LibraryItemNodeViewModel right)
    {
        var titleCmp = TitleComparer.Compare(left.DisplayTitle, right.DisplayTitle);
        return titleCmp != 0 ? titleCmp : left.Id.CompareTo(right.Id);
    }

    [RelayCommand]
    private async Task NewFolderAsync()
    {
        try
        {
            var name = await ShellDialogs.PromptTextAsync("Новая папка", "Название папки", string.Empty, "Название");
            if (name is null)
            {
                return;
            }

            var id = await CreateFolderCoreAsync(name);
            await RebuildTreeAsync(selectItemId: OpenedItemId, selectFolderId: id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanRenameFolder))]
    private async Task RenameFolderAsync()
    {
        if (GetSingleSelectedFolder() is not LibraryFolderNodeViewModel folder)
        {
            return;
        }

        try
        {
            var name = await ShellDialogs.PromptTextAsync("Переименовать папку", "Новое название", folder.Name, "Название");
            if (name is null)
            {
                return;
            }

            await RenameFolderCoreAsync(folder.Id, name);
            await RebuildTreeAsync(selectItemId: OpenedItemId, selectFolderId: folder.Id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanDeleteSelected))]
    private async Task DeleteSelectedAsync()
    {
        var (folderIds, itemIds) = ResolveDeleteSet();
        if (folderIds.Count == 0 && itemIds.Count == 0)
        {
            return;
        }

        try
        {
            var confirmed = await ShellDialogs.ConfirmAsync("Удалить", BuildDeleteConfirmMessage());
            if (!confirmed)
            {
                return;
            }

            var openItemId = OpenedItemId;
            var deletingOpenItem = openItemId is Guid openId &&
                (itemIds.Contains(openId) || IsItemInDeletedFolder(openId, folderIds));

            if (!deletingOpenItem)
            {
                await EnsureCurrentSavedAsync();
            }

            var historyItemIds = CollectDeletedItemIds(folderIds, itemIds);
            foreach (var itemId in itemIds)
            {
                await DeleteItemCoreAsync(itemId);
            }

            foreach (var folderId in folderIds)
            {
                await DeleteFolderCoreAsync(folderId);
            }

            OnItemsDeleted(historyItemIds, folderIds);

            if (deletingOpenItem)
            {
                ClearOpenedItem();
            }

            SuppressSelectionHandler = true;
            try
            {
                SelectedNode = null;
                SetSelectedNodes([]);
            }
            finally
            {
                SuppressSelectionHandler = false;
            }

            await RebuildTreeAsync(selectItemId: deletingOpenItem ? null : OpenedItemId);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    private bool CanRenameFolder() => IsSingleFolderSelected;

    private bool CanDeleteSelected()
    {
        var (folderIds, itemIds) = ResolveDeleteSet();
        return folderIds.Count > 0 || itemIds.Count > 0;
    }

    protected IReadOnlyList<ViewModelBase> EffectiveSelectedNodes
    {
        get
        {
            if (SelectedNodes.Count > 0)
            {
                return SelectedNodes;
            }

            return SelectedNode is null ? [] : [SelectedNode];
        }
    }

    protected LibraryFolderNodeViewModel? GetSingleSelectedFolder() =>
        EffectiveSelectedNodes.Count == 1 && EffectiveSelectedNodes[0] is LibraryFolderNodeViewModel folder
            ? folder
            : null;

    protected LibraryItemNodeViewModel? GetSingleSelectedItem() =>
        EffectiveSelectedNodes.Count == 1 && EffectiveSelectedNodes[0] is LibraryItemNodeViewModel item
            ? item
            : null;

    private (IReadOnlyList<Guid> FolderIds, IReadOnlyList<Guid> ItemIds) ResolveDeleteSet()
    {
        var folderIds = new HashSet<Guid>();
        var itemIds = new HashSet<Guid>();

        foreach (var node in EffectiveSelectedNodes)
        {
            switch (node)
            {
                case LibraryFolderNodeViewModel folder:
                    folderIds.Add(folder.Id);
                    break;
                case LibraryItemNodeViewModel item:
                    itemIds.Add(item.Id);
                    break;
            }
        }

        itemIds.RemoveWhere(itemId =>
        {
            var node = FindItemNode(itemId);
            return node?.FolderId is Guid folderId && folderIds.Contains(folderId);
        });

        return (folderIds.ToList(), itemIds.ToList());
    }

    private List<Guid> CollectDeletedItemIds(
        IReadOnlyList<Guid> folderIds,
        IReadOnlyList<Guid> itemIds)
    {
        var ids = new HashSet<Guid>(itemIds);
        foreach (var folderId in folderIds)
        {
            var folder = FindFolderNode(folderId);
            if (folder is null)
            {
                continue;
            }

            foreach (var item in folder.Items)
            {
                ids.Add(item.Id);
            }
        }

        return ids.ToList();
    }

    private string BuildDeleteConfirmMessage()
    {
        var selected = EffectiveSelectedNodes;
        if (selected.Count == 1 && selected[0] is LibraryFolderNodeViewModel folder)
        {
            return $"Удалить папку «{folder.Name}» и все {ItemKindPlural} в ней?";
        }

        if (selected.Count == 1 && selected[0] is LibraryItemNodeViewModel item)
        {
            return $"Удалить {ItemKindSingular} «{item.DisplayTitle}»?";
        }

        return $"Удалить выбранные элементы? Папки и {ItemKindPlural} будут удалены безвозвратно.";
    }

    private bool IsItemInDeletedFolder(Guid itemId, IReadOnlyList<Guid> folderIds)
    {
        if (folderIds.Count == 0)
        {
            return false;
        }

        var node = FindItemNode(itemId);
        return node?.FolderId is Guid folderId && folderIds.Contains(folderId);
    }

    protected Guid? ResolveTargetFolderId()
    {
        var selected = EffectiveSelectedNodes;
        if (selected.Count == 0)
        {
            return null;
        }

        var selectedSet = selected.ToHashSet();
        var lowest = EnumerateTreeNodesInDisplayOrder()
            .LastOrDefault(selectedSet.Contains);

        // Ignore stale selection left over after tree rebuild/delete (nodes no longer in TreeRoots).
        if (lowest is null)
        {
            return null;
        }

        return lowest switch
        {
            LibraryFolderNodeViewModel folder => folder.Id,
            LibraryItemNodeViewModel item => item.FolderId,
            _ => null
        };
    }

    private IEnumerable<ViewModelBase> EnumerateTreeNodesInDisplayOrder()
    {
        foreach (var root in TreeRoots)
        {
            yield return root;

            if (root is LibraryFolderNodeViewModel folder)
            {
                foreach (var item in folder.Items)
                {
                    yield return item;
                }
            }
        }
    }

    protected async Task RebuildTreeAsync(
        Guid? selectItemId = null,
        Guid? selectFolderId = null,
        bool expandSelectedParent = false)
    {
        var folders = await ListFoldersAsync();
        var items = await ListItemNodesAsync();

        // Snapshot after the queries so a fold click during the await is not overwritten.
        var expanded = TreeRoots
            .OfType<LibraryFolderNodeViewModel>()
            .ToDictionary(folder => folder.Id, folder => folder.IsExpanded);

        var folderNodes = folders
            .OrderBy(folder => folder.Name, TitleComparer)
            .Select(folder =>
            {
                var node = new LibraryFolderNodeViewModel(folder.Id, folder.Name)
                {
                    IsExpanded = expanded.TryGetValue(folder.Id, out var wasExpanded)
                        ? wasExpanded
                        : !_collapsedFolderIds.Contains(folder.Id)
                };
                node.PropertyChanged += OnFolderNodePropertyChanged;
                return node;
            })
            .ToDictionary(folder => folder.Id);

        foreach (var item in items
                     .Where(node => node.FolderId is Guid folderId && folderNodes.ContainsKey(folderId))
                     .OrderBy(node => node, Comparer<LibraryItemNodeViewModel>.Create(CompareItemNodes)))
        {
            folderNodes[item.FolderId!.Value].Items.Add(item);
        }

        var roots = new List<ViewModelBase>();
        roots.AddRange(folderNodes.Values);
        roots.AddRange(
            items
                .Where(item => item.FolderId is null)
                .OrderBy(item => item, Comparer<LibraryItemNodeViewModel>.Create(CompareItemNodes)));

        var droppedCollapsedParent = false;
        _suppressCollapsedFolderSave = true;
        SuppressSelectionHandler = true;
        try
        {
            TreeRoots.Clear();
            foreach (var root in roots)
            {
                TreeRoots.Add(root);
            }

            // Tree rebuild replaces node instances; keep SelectedNodes in sync so create
            // cannot target a folder/item that no longer exists (e.g. after deleting the only folder).
            ViewModelBase? target = null;
            if (selectItemId is Guid itemId)
            {
                target = FindItemNode(itemId);
                if (expandSelectedParent &&
                    target is LibraryItemNodeViewModel item &&
                    item.FolderId is Guid parentFolderId)
                {
                    var folder = TreeRoots.OfType<LibraryFolderNodeViewModel>()
                        .FirstOrDefault(node => node.Id == parentFolderId);
                    if (folder is not null)
                    {
                        folder.IsExpanded = true;
                        // Drop before persist: CollapsedFolderIdsAfterRebuild unions saved ids
                        // back in, which would keep the expand from sticking.
                        droppedCollapsedParent = _collapsedFolderIds.Remove(parentFolderId);
                    }
                }
            }
            else if (selectFolderId is Guid folderId && folderNodes.TryGetValue(folderId, out var folderNode))
            {
                target = folderNode;
            }

            SelectedNode = target;
            SetSelectedNodes(target is null ? [] : [target]);
        }
        finally
        {
            SuppressSelectionHandler = false;
            _suppressCollapsedFolderSave = false;
        }

        if (droppedCollapsedParent)
        {
            // In-memory set already matches the tree; IfChanged would skip the disk write.
            await PersistCollapsedFoldersAsync(CollapsedFolderIdsAfterRebuild());
        }
        else
        {
            await PersistCollapsedFoldersIfChangedAsync();
        }
    }

    private void OnFolderNodePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(LibraryFolderNodeViewModel.IsExpanded)
            || _suppressCollapsedFolderSave)
        {
            return;
        }

        _ = PersistCollapsedFoldersAsync();
    }

    private Guid[] CollectCollapsedFolderIds() =>
        TreeRoots
            .OfType<LibraryFolderNodeViewModel>()
            .Where(folder => !folder.IsExpanded)
            .Select(folder => folder.Id)
            .ToArray();

    private Guid[] CollapsedFolderIdsAfterRebuild()
    {
        var treeFolders = TreeRoots.OfType<LibraryFolderNodeViewModel>().ToList();
        var presentIds = treeFolders.Select(folder => folder.Id).ToHashSet();
        return treeFolders
            .Where(folder => !folder.IsExpanded)
            .Select(folder => folder.Id)
            .Union(_collapsedFolderIds.Where(presentIds.Contains))
            .ToArray();
    }

    private async Task PersistCollapsedFoldersIfChangedAsync()
    {
        var collapsed = CollapsedFolderIdsAfterRebuild();
        if (_collapsedFolderIds.SetEquals(collapsed))
        {
            return;
        }

        await PersistCollapsedFoldersAsync(collapsed);
    }

    private Task PersistCollapsedFoldersAsync() => PersistCollapsedFoldersAsync(CollectCollapsedFolderIds());

    private async Task PersistCollapsedFoldersAsync(Guid[] collapsed)
    {
        try
        {
            await Shell.Services.For<IUiPreferencesStore>().UseAsync(store =>
                store.Update(current => WithCollapsedFolderIds(current, collapsed)));
            _collapsedFolderIds = [.. collapsed];
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    protected LibraryFolderNodeViewModel? FindFolderNode(Guid folderId) =>
        TreeRoots.OfType<LibraryFolderNodeViewModel>().FirstOrDefault(folder => folder.Id == folderId);

    protected LibraryItemNodeViewModel? FindItemNode(Guid itemId)
    {
        foreach (var root in TreeRoots)
        {
            if (root is LibraryItemNodeViewModel item && item.Id == itemId)
            {
                return item;
            }

            if (root is LibraryFolderNodeViewModel folder)
            {
                var nested = folder.Items.FirstOrDefault(node => node.Id == itemId);
                if (nested is not null)
                {
                    return nested;
                }
            }
        }

        return null;
    }

    protected static string SanitizeFileName(string name, string fallback)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }

    protected (IReadOnlyList<Guid> ItemIds, IReadOnlyList<string> FolderNames) ResolveExportSet()
    {
        var itemIds = new HashSet<Guid>();
        var folderNames = new List<string>();

        foreach (var node in EffectiveSelectedNodes)
        {
            switch (node)
            {
                case LibraryItemNodeViewModel item:
                    itemIds.Add(item.Id);
                    break;
                case LibraryFolderNodeViewModel folder:
                    folderNames.Add(folder.Name);
                    foreach (var nested in folder.Items)
                    {
                        itemIds.Add(nested.Id);
                    }

                    break;
            }
        }

        return (itemIds.ToList(), folderNames.Distinct(StringComparer.Ordinal).ToList());
    }

    protected string SuggestExportFileName(string itemFallback, string extension, string multiDefaultName)
    {
        var selected = EffectiveSelectedNodes;
        if (selected.Count == 1 && selected[0] is LibraryItemNodeViewModel item)
        {
            return SanitizeFileName(item.DisplayTitle, itemFallback) + extension;
        }

        if (selected.Count == 1 && selected[0] is LibraryFolderNodeViewModel folder)
        {
            return SanitizeFileName(folder.Name, itemFallback) + extension;
        }

        return multiDefaultName;
    }
}
