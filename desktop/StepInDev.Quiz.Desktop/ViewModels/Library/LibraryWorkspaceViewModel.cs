using System.Collections.ObjectModel;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class LibraryWorkspaceViewModel : ViewModelBase
{
#pragma warning disable S1075 // Public GitHub releases URL used as a fixed external link and XAML tooltip.
    public const string PacksReleasesUrl = "https://github.com/step-in-dev/StepInDevQuizData/releases";
#pragma warning restore S1075

    private bool _suppressCollapsedFolderSave;
    private bool _suppressSearchProjection;
    private readonly LibraryTreeState _tree = new();
    private readonly LibraryPreferencesController _preferences;
    private readonly LibraryNavigationState _navigation = new();

    protected LibraryWorkspaceViewModel(MainViewModel shell)
    {
        Shell = shell;
        _preferences = new LibraryPreferencesController(
            shell,
            NotifyCaughtError,
            (current, order) => WithSortOrder(current, order),
            (current, ids) => WithCollapsedFolderIds(current, ids));
    }

    public MainViewModel Shell { get; }

    public ObservableCollection<ViewModelBase> TreeRoots => _tree.Roots;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectedCommand))]
    public partial ViewModelBase? SelectedNode { get; private set; }

    public IReadOnlyList<ViewModelBase> SelectedNodes { get; private set; } = [];

    public bool IsSingleFolderSelected => GetSingleSelectedFolder() is not null;

    public bool IsSingleItemSelected => GetSingleSelectedItem() is not null;

    public LibraryTarget ActiveTarget => _navigation.ActiveTarget;

    public bool IsMutatingTree { get; private set; }

    public event Action<bool>? TreeSelectionSyncRequested;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchText))]
    public partial string SearchText { get; set; } = string.Empty;

    public bool HasSearchText => !string.IsNullOrWhiteSpace(SearchText);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSortByTitle))]
    [NotifyPropertyChangedFor(nameof(IsSortByUpdatedNewest))]
    [NotifyPropertyChangedFor(nameof(IsSortByLastAttemptNewest))]
    [NotifyPropertyChangedFor(nameof(IsNonDefaultSort))]
    [NotifyPropertyChangedFor(nameof(IsDateGrouped))]
    [NotifyPropertyChangedFor(nameof(SortButtonTooltip))]
    public partial LibrarySortOrder SortOrder { get; set; } = LibrarySortOrder.Title;

    public bool IsSortByTitle => SortOrder == LibrarySortOrder.Title;

    public bool IsSortByUpdatedNewest => SortOrder == LibrarySortOrder.UpdatedNewest;

    public bool IsSortByLastAttemptNewest => SortOrder == LibrarySortOrder.LastAttemptNewest;

    /// <summary>True when the active sort order is a date mode (may lead the tree briefly during rebuild).</summary>
    public bool IsDateGrouped => LibraryTreeProjection.IsDateGroupedOrder(SortOrder);

    /// <summary>True while tree roots are date buckets — use for DnD/UI that must match the projected tree.</summary>
    public bool ShowsDateGroups => _tree.IsDateGrouped;

    public bool IsNonDefaultSort => SortOrder != LibrarySortOrder.Title;

    internal Func<DateTimeOffset> NowProvider { get; set; } = static () => DateTimeOffset.Now;

    internal Func<string, string, string, string, Task<string?>> PromptTextAsync { get; set; } =
        ShellDialogs.PromptTextAsync;

    internal Func<string, string, Task<bool>> ConfirmAsync { get; set; } = ShellDialogs.ConfirmAsync;

    internal Func<string, Task> OpenUriAsync { get; set; } = ShellDialogs.OpenUriAsync;

    public string SortButtonTooltip => SortOrder switch
    {
        LibrarySortOrder.UpdatedNewest => "Сортировка: недавно изменённые",
        LibrarySortOrder.LastAttemptNewest => "Сортировка: недавно проведённые",
        _ => "Сортировка: по названию"
    };

    public virtual bool SupportsLastAttemptSort => false;

    protected IReadOnlyList<LibraryItemNodeViewModel> AllItems => _tree.Items;

    protected abstract string ItemKindSingular { get; }

    protected abstract string ItemKindPlural { get; }

    protected abstract Guid? OpenedItemId { get; }

    protected virtual LibraryTarget OpenedTarget =>
        OpenedItemId is Guid id ? LibraryTarget.CustomItem(id) : LibraryTarget.None;

    public void SetSelectedNodes(IReadOnlyList<ViewModelBase> nodes)
    {
        SelectedNodes = nodes ?? [];
        NotifySelectionDependentCommandsChanged();
        DeleteSelectedCommand.NotifyCanExecuteChanged();
    }

    public Guid? GetTargetFolderId() => ResolveTargetFolderId();

    public (IReadOnlyList<Guid> FolderIds, IReadOnlyList<Guid> ItemIds) GetDeleteSet() =>
        ResolveDeleteSet();

    public void NotifySuccess(string message) =>
        Shell.Notifier.Show(message, NotificationType.Success);

    public void NotifyWarning(string message) =>
        Shell.Notifier.Show(message, NotificationType.Warning);

    public void NotifyError(string message) =>
        Shell.Notifier.Show(message, NotificationType.Error);

    public void NotifyCaughtError(Exception ex) => Shell.NotifyCaughtError(ex);

    public abstract Task EnsureCurrentSavedAsync();

    public async Task MoveItemByDragAsync(Guid itemId, Guid? folderId)
    {
        // Date buckets are not folders; DnD is disabled while roots are date groups.
        if (ShowsDateGroups)
        {
            return;
        }

        var itemNode = FindItemNode(itemId);
        if (itemNode is null || itemNode.FolderId == folderId)
        {
            return;
        }

        try
        {
            await EnsureCurrentSavedAsync();
            await MoveItemCoreAsync(itemId, folderId);
            var version = await RebuildTreeAsync(
                selectTarget: LibraryTarget.CustomItem(itemId),
                expandSelectedParent: true);
            if (OpenedTarget != LibraryTarget.CustomItem(itemId))
            {
                await OpenItemAsync(itemId, version);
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

    protected abstract Task OpenItemAsync(Guid itemId, int navigationVersion);

    protected abstract void ClearOpenedItem();

    protected virtual void CancelOpenedItemPendingSave()
    {
    }

    protected virtual void ResumeOpenedItemPendingSave()
    {
    }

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

    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    [RelayCommand]
    private async Task OpenPacksReleasesAsync()
    {
        try
        {
            await OpenUriAsync(PacksReleasesUrl);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private void SetSortOrder(LibrarySortOrder order) => SortOrder = order;

    partial void OnSearchTextChanged(string value)
    {
        if (!_suppressSearchProjection)
        {
            if (HasBuiltInCatalog)
            {
                RebuildBuiltInTree(revealSelected: ActiveTarget.Kind == LibraryTargetKind.BuiltInItem);
            }

            _ = ReprojectKeepingSelectionAsync();
        }
    }

    partial void OnSortOrderChanged(LibrarySortOrder value)
    {
        if (_preferences.IsSortSaveSuppressed)
        {
            return;
        }

        _ = ReprojectKeepingSelectionAsync();
        _ = _preferences.PersistSortOrderAsync(value);
    }

    partial void OnSelectedNodeChanged(ViewModelBase? value)
    {
        NotifySelectionDependentCommandsChanged();
        DeleteSelectedCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private async Task NewFolderAsync()
    {
        try
        {
            var name = await PromptTextAsync("Новая папка", "Название папки", string.Empty, "Название");
            if (name is null)
            {
                return;
            }

            var id = await CreateFolderCoreAsync(name);
            if (IsDateGrouped)
            {
                _preferences.RunWithoutSortSave(() => SortOrder = LibrarySortOrder.Title);
                await RebuildTreeAsync(selectTarget: LibraryTarget.Folder(id));
                await _preferences.PersistSortOrderAsync(LibrarySortOrder.Title);
                return;
            }

            await RebuildTreeAsync(selectTarget: LibraryTarget.Folder(id));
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
            var name = await PromptTextAsync("Переименовать папку", "Новое название", folder.Name, "Название");
            if (name is null)
            {
                return;
            }

            await RenameFolderCoreAsync(folder.Id, name);
            await RebuildTreeAsync(selectTarget: LibraryTarget.Folder(folder.Id));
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
            var confirmed = await ConfirmAsync(
                "Удалить",
                LibrarySelection.BuildDeleteConfirmMessage(EffectiveSelectedNodes, ItemKindSingular, ItemKindPlural));
            if (!confirmed)
            {
                return;
            }

            var openItemId = OpenedItemId;
            var deletingOpenItem = openItemId is Guid openId &&
                (itemIds.Contains(openId) || LibrarySelection.IsItemInDeletedFolder(openId, folderIds, _tree));

            if (deletingOpenItem)
            {
                CancelOpenedItemPendingSave();
            }
            else
            {
                await EnsureCurrentSavedAsync();
            }

            try
            {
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
                await AfterDeleteAsync();

                if (deletingOpenItem)
                {
                    ClearOpenedItem();
                }

                await RebuildTreeAsync(
                    selectTarget: deletingOpenItem ? LibraryTarget.None : OpenedTarget);
            }
            catch
            {
                if (deletingOpenItem)
                {
                    ResumeOpenedItemPendingSave();
                }

                throw;
            }
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    protected virtual Task AfterDeleteAsync() => Task.CompletedTask;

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

    public LibraryFolderNodeViewModel? FindFolderNode(Guid folderId) => _tree.FindFolder(folderId);

    protected LibraryItemNodeViewModel? FindItemNode(Guid itemId) => _tree.FindItem(itemId);

    protected LibraryItemNodeViewModel? FindVisibleItemNode(Guid itemId) => _tree.FindVisibleItem(itemId);

    protected static string SanitizeFileName(string name, string fallback) =>
        LibrarySelection.SanitizeFileName(name, fallback);

    protected (IReadOnlyList<Guid> ItemIds, IReadOnlyList<string> FolderNames) ResolveExportSet() =>
        LibrarySelection.ResolveExportSet(EffectiveSelectedNodes, _tree);

    protected string SuggestExportFileName(string itemFallback, string extension, string multiDefaultName) =>
        LibrarySelection.SuggestExportFileName(EffectiveSelectedNodes, itemFallback, extension, multiDefaultName);
}
