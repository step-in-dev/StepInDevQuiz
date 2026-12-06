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
    private bool _suppressTreePaneWidthSave;
    private bool _suppressCollapsedFolderSave;
    private bool _suppressSortSave;
    private bool _suppressSearchProjection;
    private readonly LibraryTreeState _tree = new();
    private readonly DebounceGate _treePaneWidthSave = new();

    protected LibraryWorkspaceViewModel(MainViewModel shell)
    {
        Shell = shell;
    }

    protected MainViewModel Shell { get; }

    protected bool SuppressSelectionHandler { get; set; }

    public ObservableCollection<ViewModelBase> TreeRoots => _tree.Roots;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectedCommand))]
    public partial ViewModelBase? SelectedNode { get; set; }

    public IReadOnlyList<ViewModelBase> SelectedNodes { get; private set; } = [];

    public bool IsSingleFolderSelected => GetSingleSelectedFolder() is not null;

    public bool IsSingleItemSelected => GetSingleSelectedItem() is not null;

    [ObservableProperty]
    public partial double TreePaneWidth { get; set; } = UiPreferences.DefaultTreePaneWidth;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchText))]
    public partial string SearchText { get; set; } = string.Empty;

    public bool HasSearchText => !string.IsNullOrWhiteSpace(SearchText);

    [ObservableProperty]
    public partial bool HasNoSearchResults { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSortByTitle))]
    [NotifyPropertyChangedFor(nameof(IsSortByUpdatedNewest))]
    [NotifyPropertyChangedFor(nameof(IsSortByLastAttemptNewest))]
    [NotifyPropertyChangedFor(nameof(IsNonDefaultSort))]
    [NotifyPropertyChangedFor(nameof(SortButtonTooltip))]
    public partial LibrarySortOrder SortOrder { get; set; } = LibrarySortOrder.Title;

    public bool IsSortByTitle => SortOrder == LibrarySortOrder.Title;

    public bool IsSortByUpdatedNewest => SortOrder == LibrarySortOrder.UpdatedNewest;

    public bool IsSortByLastAttemptNewest => SortOrder == LibrarySortOrder.LastAttemptNewest;

    public bool IsNonDefaultSort => SortOrder != LibrarySortOrder.Title;

    public string SortButtonTooltip => SortOrder switch
    {
        LibrarySortOrder.UpdatedNewest => "Сортировка: сначала новые",
        LibrarySortOrder.LastAttemptNewest => "Сортировка: недавно проведённые",
        _ => "Сортировка: по названию"
    };

    public virtual bool SupportsLastAttemptSort => false;

    protected IReadOnlyList<LibraryItemNodeViewModel> AllItems => _tree.Items;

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
        OnItemTitleUpdated(node);
        // Date orders keep the row in place while the title is being typed.
        if (SortOrder == LibrarySortOrder.Title)
        {
            ReorderItemNode(node);
        }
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

    protected abstract LibrarySortOrder ReadSortOrder(UiPreferences preferences);

    protected abstract UiPreferences WithSortOrder(UiPreferences current, LibrarySortOrder order);

    protected virtual void OnItemsDeleted(IReadOnlyList<Guid> itemIds, IReadOnlyList<Guid> folderIds)
    {
    }

    protected virtual void OnItemsSnapshotReady(IReadOnlyList<LibraryItemNodeViewModel> items)
    {
    }

    protected virtual void OnItemTitleUpdated(LibraryItemNodeViewModel node)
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

        _tree.CollapsedFolderIds = [.. ReadCollapsedFolderIds(preferences)];
        _suppressSortSave = true;
        try
        {
            SortOrder = ReadSortOrder(preferences);
        }
        finally
        {
            _suppressSortSave = false;
        }
    }

    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    [RelayCommand]
    private void SetSortOrder(LibrarySortOrder order) => SortOrder = order;

    partial void OnSearchTextChanged(string value)
    {
        if (!_suppressSearchProjection)
        {
            _ = ReprojectKeepingSelectionAsync();
        }
    }

    partial void OnSortOrderChanged(LibrarySortOrder value)
    {
        if (_suppressSortSave)
        {
            return;
        }

        _ = ReprojectKeepingSelectionAsync();
        _ = PersistSortOrderAsync(value);
    }

    private Task ReprojectKeepingSelectionAsync()
    {
        var folder = SelectedNode as LibraryFolderNodeViewModel;
        return ApplyTreeProjectionAsync(folder is null ? OpenedItemId : null, folder?.Id, false, revealTarget: false);
    }

    private async Task PersistSortOrderAsync(LibrarySortOrder order)
    {
        try
        {
            await Shell.Services.For<IUiPreferencesStore>().UseAsync(store =>
                store.Update(current => WithSortOrder(current, order)));
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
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

        var node = _tree.FindVisibleItem(openId);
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

    protected void ReorderItemNode(LibraryItemNodeViewModel node)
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

    private int CompareItemNodes(LibraryItemNodeViewModel left, LibraryItemNodeViewModel right) =>
        LibraryTreeProjection.CompareItems(left, right, SortOrder);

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
            var confirmed = await ShellDialogs.ConfirmAsync(
                "Удалить",
                LibrarySelection.BuildDeleteConfirmMessage(EffectiveSelectedNodes, ItemKindSingular, ItemKindPlural));
            if (!confirmed)
            {
                return;
            }

            var openItemId = OpenedItemId;
            var deletingOpenItem = openItemId is Guid openId &&
                (itemIds.Contains(openId) || LibrarySelection.IsItemInDeletedFolder(openId, folderIds, _tree));

            if (!deletingOpenItem)
            {
                await EnsureCurrentSavedAsync();
            }

            var historyItemIds = LibrarySelection.CollectDeletedItemIds(folderIds, itemIds, _tree);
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

    private (IReadOnlyList<Guid> FolderIds, IReadOnlyList<Guid> ItemIds) ResolveDeleteSet() =>
        LibrarySelection.ResolveDeleteSet(EffectiveSelectedNodes, _tree);

    protected Guid? ResolveTargetFolderId() =>
        LibrarySelection.ResolveTargetFolderId(EffectiveSelectedNodes, _tree);

    protected async Task RebuildTreeAsync(
        Guid? selectItemId = null,
        Guid? selectFolderId = null,
        bool expandSelectedParent = false)
    {
        var folders = await ListFoldersAsync();
        var items = await ListItemNodesAsync();
        _tree.SetSnapshot(folders, items);
        OnItemsSnapshotReady(_tree.Items);
        await ApplyTreeProjectionAsync(selectItemId, selectFolderId, expandSelectedParent, revealTarget: true);
    }

    private async Task ApplyTreeProjectionAsync(
        Guid? selectItemId,
        Guid? selectFolderId,
        bool expandSelectedParent,
        bool revealTarget)
    {
        var droppedCollapsedParent = ApplyTreeProjection(selectItemId, selectFolderId, expandSelectedParent, revealTarget);
        if (_tree.IsFiltered)
        {
            // Filtered trees hide folders; only the explicit parent expand is worth saving.
            if (droppedCollapsedParent)
            {
                await PersistCollapsedFoldersAsync([.. _tree.CollapsedFolderIds]);
            }
        }
        else if (droppedCollapsedParent)
        {
            // In-memory set already matches the tree; IfChanged would skip the disk write.
            await PersistCollapsedFoldersAsync(_tree.CollapsedFolderIdsAfterRebuild());
        }
        else
        {
            await PersistCollapsedFoldersIfChangedAsync();
        }
    }

    private bool ApplyTreeProjection(
        Guid? selectItemId,
        Guid? selectFolderId,
        bool expandSelectedParent,
        bool revealTarget)
    {
        var projection = _tree.Project(SortOrder, SearchText);
        if (revealTarget && projection.IsFiltered && _tree.IsHiddenTarget(projection, selectItemId, selectFolderId))
        {
            // A newly created/imported/moved item must be visible and selected, so drop the filter.
            _suppressSearchProjection = true;
            try
            {
                SearchText = string.Empty;
            }
            finally
            {
                _suppressSearchProjection = false;
            }

            projection = _tree.Project(SortOrder, SearchText);
        }

        var droppedCollapsedParent = false;
        _suppressCollapsedFolderSave = true;
        SuppressSelectionHandler = true;
        try
        {
            TreeRoots.Clear();
            _tree.IsFiltered = projection.IsFiltered;
            foreach (var folder in projection.Folders)
            {
                folder.PropertyChanged += OnFolderNodePropertyChanged;
            }

            foreach (var root in projection.Roots)
            {
                TreeRoots.Add(root);
            }

            HasNoSearchResults = projection.IsFiltered && projection.Roots.Count == 0;

            // Tree rebuild replaces node instances; keep SelectedNodes in sync so create
            // cannot target a folder/item that no longer exists (e.g. after deleting the only folder).
            ViewModelBase? target = null;
            if (selectItemId is Guid itemId)
            {
                target = _tree.FindVisibleItem(itemId);
                if (expandSelectedParent &&
                    target is LibraryItemNodeViewModel item &&
                    item.FolderId is Guid parentFolderId &&
                    _tree.FindFolder(parentFolderId) is { } folder)
                {
                    folder.IsExpanded = true;
                    // Drop before persist: CollapsedFolderIdsAfterRebuild unions saved ids
                    // back in, which would keep the expand from sticking.
                    droppedCollapsedParent = _tree.CollapsedFolderIds.Remove(parentFolderId);
                }
            }
            else if (selectFolderId is Guid folderId)
            {
                target = _tree.FindFolder(folderId);
            }

            SelectedNode = target;
            SetSelectedNodes(target is null ? [] : [target]);
        }
        finally
        {
            SuppressSelectionHandler = false;
            _suppressCollapsedFolderSave = false;
        }

        return droppedCollapsedParent;
    }

    private void OnFolderNodePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Search auto-expands folders; that must not overwrite the saved collapsed state.
        if (e.PropertyName != nameof(LibraryFolderNodeViewModel.IsExpanded)
            || _suppressCollapsedFolderSave
            || _tree.IsFiltered)
        {
            return;
        }

        _ = PersistCollapsedFoldersAsync(_tree.CollectCollapsedFolderIds());
    }

    private async Task PersistCollapsedFoldersIfChangedAsync()
    {
        var collapsed = _tree.CollapsedFolderIdsAfterRebuild();
        if (_tree.CollapsedFolderIds.SetEquals(collapsed))
        {
            return;
        }

        await PersistCollapsedFoldersAsync(collapsed);
    }

    private async Task PersistCollapsedFoldersAsync(Guid[] collapsed)
    {
        try
        {
            await Shell.Services.For<IUiPreferencesStore>().UseAsync(store =>
                store.Update(current => WithCollapsedFolderIds(current, collapsed)));
            _tree.CollapsedFolderIds = [.. collapsed];
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    protected LibraryFolderNodeViewModel? FindFolderNode(Guid folderId) => _tree.FindFolder(folderId);

    protected LibraryItemNodeViewModel? FindItemNode(Guid itemId) => _tree.FindItem(itemId);

    protected static string SanitizeFileName(string name, string fallback) =>
        LibrarySelection.SanitizeFileName(name, fallback);

    protected (IReadOnlyList<Guid> ItemIds, IReadOnlyList<string> FolderNames) ResolveExportSet() =>
        LibrarySelection.ResolveExportSet(EffectiveSelectedNodes, _tree);

    protected string SuggestExportFileName(string itemFallback, string extension, string multiDefaultName) =>
        LibrarySelection.SuggestExportFileName(EffectiveSelectedNodes, itemFallback, extension, multiDefaultName);
}

