using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class TypingWorkspaceViewModel : LibraryWorkspaceViewModel
{
    private static readonly LibraryTarget CatalogTarget = LibraryTarget.WorkspacePanel("catalog");

    private TypingTextEditorViewModel? _editor;
    private TypingCatalogSettingsViewModel? _catalog;
    private IReadOnlyList<BuiltInTypingText> _builtInTexts = [];
    private bool _suppressLanguageFilterProjection;

    public TypingWorkspaceViewModel(MainViewModel shell) : base(shell) { }
    internal TypingTextEditorViewModel? Editor => _editor;

    internal Func<Task<string?>>? PickOpenTxtPathAsync { get; set; }
    internal Func<string, Task<string?>>? PickSaveTxtPathAsync { get; set; }

    [ObservableProperty]
    public partial TypingLanguage? SelectedLanguageFilter { get; set; }

    [ObservableProperty]
    public partial string CatalogCode { get; set; } = string.Empty;

    public bool IsCatalogSelected => ActiveTarget == CatalogTarget;

    [ObservableProperty]
    public partial ViewModelBase? SelectedRightPane { get; set; }

    public bool IsFilterAll => SelectedLanguageFilter is null;

    public bool IsFilterRu => SelectedLanguageFilter == TypingLanguage.Ru;

    public bool IsFilterEn => SelectedLanguageFilter == TypingLanguage.En;

    public bool IsFilterBe => SelectedLanguageFilter == TypingLanguage.Be;

    protected override string ItemKindSingular => "текст";

    protected override string ItemKindPlural => "тексты";

    public override string CustomSectionTitle => "МОИ ТЕКСТЫ";

    public override string EmptyCustomText => "Пока нет своих текстов";

    public override bool HasBuiltInCatalog => true;

    protected override Guid? OpenedItemId => _editor is { IsCustom: true } editor ? editor.Id : null;

    protected override LibraryTarget OpenedTarget => ResolveOpenedTarget();

    private LibraryTarget ResolveOpenedTarget()
    {
        if (_editor is { IsCustom: true } custom)
        {
            return LibraryTarget.CustomItem(custom.Id);
        }

        if (_editor is { IsBuiltIn: true, BuiltInId: { } builtInId })
        {
            return LibraryTarget.BuiltInItem(builtInId);
        }

        return _catalog is not null && ReferenceEquals(SelectedRightPane, _catalog)
            ? CatalogTarget
            : LibraryTarget.None;
    }

    public TypingTextNodeViewModel? FindCustomNode(Guid id) =>
        FindVisibleItemNode(id) as TypingTextNodeViewModel;

    public override async Task EnsureCurrentSavedAsync()
    {
        if (_editor is not null)
        {
            await _editor.SaveQuietAsync();
        }

        if (_catalog is not null && ReferenceEquals(SelectedRightPane, _catalog))
        {
            await _catalog.SaveQuietAsync();
        }
    }

    protected override async Task<IReadOnlyList<(Guid Id, string Name)>> ListFoldersAsync()
    {
        var folders = await Shell.Services.For<ITypingFolderService>().UseAsync(service => service.List());
        return folders.Select(folder => (folder.Id, folder.Name)).ToList();
    }

    protected override async Task<IReadOnlyList<LibraryItemNodeViewModel>> ListItemNodesAsync()
    {
        if (string.IsNullOrEmpty(CatalogCode))
        {
            CatalogCode = (await Shell.Services.For<ITypingCatalogService>().UseAsync(s => s.GetSettings())).Code;
        }

        if (_builtInTexts.Count == 0)
        {
            _builtInTexts = await Shell.Services.For<IBuiltInTypingTexts>().UseAsync(t => Task.FromResult(t.All));
        }

        var items = await Shell.Services.For<ITypingTextService>().UseAsync(service => service.ListLibrary());
        _catalog?.SyncCustomTexts(items);
        return items.Select(item => (LibraryItemNodeViewModel)new TypingTextNodeViewModel(item)).ToList();
    }

    protected override Task MoveItemCoreAsync(Guid itemId, Guid? folderId) =>
        Shell.Services.For<ITypingTextService>().UseAsync(service => service.MoveToFolder(itemId, folderId));

    protected override Task<Guid> CreateFolderCoreAsync(string name) =>
        Shell.Services.For<ITypingFolderService>().UseAsync(service => service.Create(name));

    protected override Task RenameFolderCoreAsync(Guid folderId, string name) =>
        Shell.Services.For<ITypingFolderService>().UseAsync(service => service.Rename(folderId, name));

    protected override Task DeleteFolderCoreAsync(Guid folderId) =>
        Shell.Services.For<ITypingFolderService>().UseAsync(service => service.Delete(folderId));

    protected override Task DeleteItemCoreAsync(Guid itemId) =>
        Shell.Services.For<ITypingTextService>().UseAsync(service => service.Delete(itemId));

    protected override async Task OpenItemAsync(Guid itemId, int navigationVersion)
    {
        var details = await Shell.Services.For<ITypingTextService>().UseAsync(service => service.GetById(itemId));
        if (!IsNavigationCurrent(navigationVersion))
        {
            return;
        }

        DetachEditor();
        _editor = new TypingTextEditorViewModel(Shell, this, details);
        SelectedRightPane = _editor;
    }

    protected override Task OpenBuiltInItemAsync(string builtInId, int navigationVersion)
    {
        if (!IsNavigationCurrent(navigationVersion))
        {
            return Task.CompletedTask;
        }

        var text = BuiltInText(builtInId)
            ?? (FindBuiltInNode(builtInId) as TypingBuiltInItemNodeViewModel)?.Text;
        if (text is null)
        {
            throw new InvalidOperationException("Встроенный текст не найден.");
        }

        DetachEditor();
        _editor = new TypingTextEditorViewModel(Shell, this, text);
        SelectedRightPane = _editor;
        return Task.CompletedTask;
    }

    protected override async Task OpenWorkspacePanelAsync(string key, int navigationVersion)
    {
        if (!string.Equals(key, CatalogTarget.Key, StringComparison.Ordinal))
        {
            return;
        }

        _catalog ??= new TypingCatalogSettingsViewModel(Shell, this);
        await _catalog.LoadAsync();
        if (!IsNavigationCurrent(navigationVersion))
        {
            return;
        }

        DetachEditor();
        SelectedRightPane = _catalog;
    }

    protected override void OnActiveTargetChanged() => OnPropertyChanged(nameof(IsCatalogSelected));

    protected override void ClearOpenedItem()
    {
        DetachEditor();
        _catalog?.Detach();
        SelectedRightPane = null;
        Shell.ResetSaveStatus();
    }

    protected override void CancelOpenedItemPendingSave() => _editor?.Detach();

    protected override void ResumeOpenedItemPendingSave() => _editor?.ResumeAutosave();

    protected override IReadOnlyList<Guid> ReadCollapsedFolderIds(UiPreferences preferences) =>
        preferences.TypingCollapsedFolderIds ?? [];

    protected override UiPreferences WithCollapsedFolderIds(UiPreferences current, IReadOnlyList<Guid> ids) =>
        current with { TypingCollapsedFolderIds = ids };

    protected override LibrarySortOrder ReadSortOrder(UiPreferences preferences) => preferences.TypingSortOrder;

    protected override UiPreferences WithSortOrder(UiPreferences current, LibrarySortOrder order) =>
        current with { TypingSortOrder = order };

    protected override bool MatchesAdditionalFilter(LibraryItemNodeViewModel item) =>
        item is not TypingTextNodeViewModel text
        || SelectedLanguageFilter is null
        || text.Language == SelectedLanguageFilter;

    protected override void OnItemsSnapshotReady(IReadOnlyList<LibraryItemNodeViewModel> items)
    {
        var showBadge = SelectedLanguageFilter is null;
        foreach (var item in items.OfType<TypingTextNodeViewModel>())
        {
            item.SetShowLanguageBadge(showBadge);
        }
    }

    protected override (IReadOnlyList<ViewModelBase> Roots, int ItemCount) BuildBuiltInProjection(
        IReadOnlyDictionary<string, bool> groupExpanded,
        bool isSearching,
        string searchText) =>
        TypingBuiltInProjection.Build(_builtInTexts, SelectedLanguageFilter, searchText, groupExpanded, isSearching);

    protected override string DeleteConfirmMessage()
    {
        if (GetSingleSelectedFolder() is { } folder)
        {
            var hidden = AllItems.Count(item => item.FolderId == folder.Id) - folder.ItemCount;
            if (hidden > 0)
            {
                return $"В папке «{folder.Name}» есть тексты, которые сейчас скрыты. Папка и все тексты в ней будут удалены. Продолжить?";
            }
        }

        return base.DeleteConfirmMessage();
    }

    internal void MarkTextSaved(Guid textId)
    {
        Shell.MarkSaved();
        if (_editor is not { IsCustom: true } editor || editor.Id != textId
            || FindItemNode(textId) is not TypingTextNodeViewModel node)
        {
            return;
        }

        ApplyEditorToNode(node, editor);
        MarkItemUpdated(node);
        if (ShouldReprojectAfterSave(node))
        {
            _ = ReprojectKeepingSelectionAsync();
        }
    }

    internal void MarkTextCodeChanged(Guid textId)
    {
        if (_editor is not { } editor || editor.Id != textId
            || FindItemNode(textId) is not TypingTextNodeViewModel node)
        {
            return;
        }

        node.UpdateCode(editor.Code);
        MarkItemUpdated(node);
        if (HasSearchText)
        {
            _ = ReprojectKeepingSelectionAsync();
        }
    }

    internal void SyncEditorRow(TypingTextEditorViewModel editor)
    {
        if (FindItemNode(editor.Id) is not TypingTextNodeViewModel node)
        {
            return;
        }

        var titleChanged = !string.Equals(
            node.DisplayTitle,
            TypingText.DisplayTitle(editor.Title),
            StringComparison.Ordinal);
        ApplyEditorToNode(node, editor);
        if (titleChanged && SortOrder == LibrarySortOrder.Title)
        {
            ReorderItemNode(node);
        }

        if (SelectedLanguageFilter is { } filter && editor.Language != filter)
        {
            _ = ReprojectKeepingSelectionAsync();
        }
    }

    [RelayCommand]
    private Task SelectCatalogAsync() => NavigateToAsync(CatalogTarget);

    [RelayCommand]
    private void FilterAll() => SetFilter(null);

    [RelayCommand]
    private void FilterRu() => SetFilter(TypingLanguage.Ru);

    [RelayCommand]
    private void FilterEn() => SetFilter(TypingLanguage.En);

    [RelayCommand]
    private void FilterBe() => SetFilter(TypingLanguage.Be);

    [RelayCommand]
    private async Task NewTextAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var language = SelectedLanguageFilter ?? TypingLanguage.Ru;
            var folderId = ResolveTargetFolderId();
            var id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.Create(string.Empty, language, string.Empty, folderId));
            await OpenCreatedCustomAsync(id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task ImportTxtAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var path = PickOpenTxtPathAsync is not null
                ? await PickOpenTxtPathAsync()
                : await ShellDialogs.PickOpenTxtPathAsync();
            if (path is null)
            {
                return;
            }

            var body = await TypingTxtExport.ReadAsync(path);
            var title = Path.GetFileNameWithoutExtension(path).Trim();
            if (title.Length > TypingLimits.MaxTitleLength)
            {
                title = title[..TypingLimits.MaxTitleLength].TrimEnd();
            }

            var language = SelectedLanguageFilter ?? TypingLanguage.Ru;
            var folderId = ResolveTargetFolderId();
            var id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.Create(title, language, body, folderId));
            await OpenCreatedCustomAsync(id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task ExportSelectedAsync()
    {
        if (GetSingleSelectedItem() is not TypingTextNodeViewModel selected)
        {
            return;
        }

        if (_editor is { IsCustom: true } editor && editor.Id == selected.Id)
        {
            await editor.ExportTxtCommand.ExecuteAsync(null);
            return;
        }

        try
        {
            await EnsureCurrentSavedAsync();
            var details = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.GetById(selected.Id));
            await TypingTxtExport.SaveAsync(details.Title, details.Body, PickSaveTxtPathAsync, NotifySuccess);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task DuplicateBuiltInAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            if (ResolveDuplicateBuiltIn() is not { } source)
            {
                return;
            }

            var id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.DuplicateBuiltIn(source.Id, folderId: null));
            RevealDuplicatedLanguage(source.Language);
            await OpenCreatedCustomAsync(id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    private (string Id, TypingLanguage Language)? ResolveDuplicateBuiltIn()
    {
        if (SelectedBuiltInNode is TypingBuiltInItemNodeViewModel selected)
        {
            return (selected.Id, selected.Language);
        }

        if (ActiveTarget is { Kind: LibraryTargetKind.BuiltInItem, Key: { } key }
            && BuiltInText(key) is { } fromTarget)
        {
            return (fromTarget.Id, fromTarget.Language);
        }

        return _editor is { IsBuiltIn: true, BuiltInId: { } editorId }
            ? (editorId, _editor.Language)
            : null;
    }

    private BuiltInTypingText? BuiltInText(string id) =>
        _builtInTexts.FirstOrDefault(text => text.Id == id);

    private void RevealDuplicatedLanguage(TypingLanguage language)
    {
        if (SelectedLanguageFilter is { } filter && filter != language)
        {
            _suppressLanguageFilterProjection = true;
            SelectedLanguageFilter = language;
            _suppressLanguageFilterProjection = false;
        }
    }

    private bool ShouldReprojectAfterSave(TypingTextNodeViewModel node) =>
        !IsDateGrouped && NeedsFilterReproject(node);

    private bool NeedsFilterReproject(TypingTextNodeViewModel node) =>
        HasSearchText
        || FindVisibleItemNode(node.Id) is null
        || (SelectedLanguageFilter is { } filter && node.Language != filter);

    private void SetFilter(TypingLanguage? language) => SelectedLanguageFilter = language;

    partial void OnSelectedLanguageFilterChanged(TypingLanguage? value)
    {
        OnPropertyChanged(nameof(IsFilterAll));
        OnPropertyChanged(nameof(IsFilterRu));
        OnPropertyChanged(nameof(IsFilterEn));
        OnPropertyChanged(nameof(IsFilterBe));
        OnItemsSnapshotReady(AllItems);
        if (_suppressLanguageFilterProjection)
        {
            return;
        }

        RebuildBuiltInTree(revealSelected: ActiveTarget.Kind == LibraryTargetKind.BuiltInItem);
        _ = ReprojectKeepingSelectionAsync();
    }

    internal Task OpenCustomAsync(Guid id) => NavigateToAsync(LibraryTarget.CustomItem(id));

    private async Task OpenCreatedCustomAsync(Guid id)
    {
        var version = await RebuildTreeAsync(
            selectTarget: LibraryTarget.CustomItem(id),
            expandSelectedParent: true);
        await OpenItemAsync(id, version);
    }

    private void ApplyEditorToNode(TypingTextNodeViewModel node, TypingTextEditorViewModel editor)
    {
        node.UpdateFromEditor(editor);
        node.SetShowLanguageBadge(SelectedLanguageFilter is null);
    }

    private void DetachEditor()
    {
        _editor?.Detach();
        _editor = null;
    }
}
