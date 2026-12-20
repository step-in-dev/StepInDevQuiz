using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class TypingWorkspaceViewModel : LibraryWorkspaceViewModel
{
    private TypingTextEditorViewModel? _editor;
    private TypingCatalogSettingsViewModel? _catalog;
    private IReadOnlyList<BuiltInTypingText> _builtInTexts = [];
    private bool _suppressLanguageFilterProjection;

    public TypingWorkspaceViewModel(MainViewModel shell)
        : base(shell)
    {
    }

    internal TypingTextEditorViewModel? Editor => _editor;

    internal Func<Task<string?>>? PickOpenTxtPathAsync { get; set; }

    [ObservableProperty]
    public partial TypingLanguage? SelectedLanguageFilter { get; set; }

    [ObservableProperty]
    public partial string CatalogCode { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsCatalogSelected { get; set; }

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

    protected override string? OpenedBuiltInId => _editor is { IsBuiltIn: true } editor ? editor.BuiltInId : null;

    public TypingTextNodeViewModel? FindCustomNode(Guid id) =>
        FindVisibleItemNode(id) as TypingTextNodeViewModel;

    public override async Task EnsureCurrentSavedAsync()
    {
        if (_editor is not null)
        {
            await _editor.SaveQuietAsync();
        }

        if (_catalog is not null && IsCatalogSelected)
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

    protected override Task OpenItemAsync(Guid itemId) => OpenCustomAsync(itemId);

    protected override Task OpenBuiltInItemAsync(LibraryBuiltInItemNodeViewModel item)
    {
        if (item is TypingBuiltInItemNodeViewModel builtIn)
        {
            DetachEditor();
            IsCatalogSelected = false;
            _editor = new TypingTextEditorViewModel(Shell, this, builtIn.Text);
            SelectedRightPane = _editor;
        }

        return Task.CompletedTask;
    }

    protected override void ClearOpenedItem()
    {
        DetachEditor();
        SelectedRightPane = null;
        IsCatalogSelected = false;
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

        if ((HasSearchText && titleChanged)
            || (SelectedLanguageFilter is { } filter && editor.Language != filter))
        {
            _ = ReprojectKeepingSelectionAsync();
        }
    }

    [RelayCommand]
    private async Task SelectCatalogAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            DetachEditor();
            IsCatalogSelected = true;
            ClearAllTreeSelection();
            _catalog ??= new TypingCatalogSettingsViewModel(Shell, this);
            await _catalog.LoadAsync();
            SelectedRightPane = _catalog;
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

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

            var body = await ReadImportTextAsync(path);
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
            if (_editor is not null)
            {
                await _editor.ExportTxtCommand.ExecuteAsync(null);
            }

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
            await TypingTxtExport.SaveAsync(details.Title, details.Body, _editor?.PickSaveTxtPathAsync, NotifySuccess);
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
            var builtInId = SelectedBuiltInId() ?? EditorBuiltInId();
            if (builtInId is null)
            {
                return;
            }

            var id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.DuplicateBuiltIn(builtInId, folderId: null));
            RevealDuplicatedLanguage();
            await OpenCreatedCustomAsync(id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    private string? SelectedBuiltInId() =>
        SelectedBuiltInNode is TypingBuiltInItemNodeViewModel selected ? selected.Id : null;

    private string? EditorBuiltInId() =>
        _editor is { IsBuiltIn: true, BuiltInId: { } editorId } ? editorId : null;

    private void RevealDuplicatedLanguage()
    {
        TypingLanguage? language = _editor is { IsBuiltIn: true } editor
            ? editor.Language
            : (SelectedBuiltInNode as TypingBuiltInItemNodeViewModel)?.Language;
        if (language is { } copy && SelectedLanguageFilter is { } filter && filter != copy)
        {
            _suppressLanguageFilterProjection = true;
            SelectedLanguageFilter = copy;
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

        _ = ReprojectKeepingSelectionAsync();
        RebuildBuiltInTree(revealSelected: OpenedBuiltInId is not null);
    }

    internal async Task OpenCustomAsync(Guid id)
    {
        if (_editor is { IsCustom: true } current && current.Id == id)
        {
            SelectCustomNode(id);
            return;
        }

        var selectedAtStart = SelectedNode;
        try
        {
            await EnsureCurrentSavedAsync();
            if (IsStaleCustomOpen(id, selectedAtStart))
            {
                return;
            }

            var details = await Shell.Services.For<ITypingTextService>().UseAsync(service => service.GetById(id));
            if (IsStaleCustomOpen(id, selectedAtStart))
            {
                return;
            }

            DetachEditor();
            IsCatalogSelected = false;
            ClearBuiltInSelection();
            _editor = new TypingTextEditorViewModel(Shell, this, details);
            SelectedRightPane = _editor;
            SelectCustomNode(id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
            RestoreBuiltInOrCustomSelection();
        }
    }

    private bool IsStaleCustomOpen(Guid id, ViewModelBase? selectedAtStart) =>
        !ReferenceEquals(SelectedNode, selectedAtStart)
        && (SelectedNode is not TypingTextNodeViewModel node || node.Id != id);

    private void SelectCustomNode(Guid id)
    {
        if (FindCustomNode(id) is not { } node)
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

    private async Task OpenCreatedCustomAsync(Guid id)
    {
        IsCustomSectionExpanded = true;
        await RebuildTreeAsync(selectItemId: id, expandSelectedParent: true);
        await OpenCustomAsync(id);
    }

    private void ApplyEditorToNode(TypingTextNodeViewModel node, TypingTextEditorViewModel editor)
    {
        var stats = TypingTextNormalizer.ComputeStats(editor.Body);
        node.Apply(new TypingTextLibraryEntry(
            editor.Id, editor.Title, editor.Language, editor.Code, node.FolderId,
            stats.CharCount, stats.WordCount, editor.IsReady,
            node.CreatedAt ?? DateTimeOffset.UtcNow, node.UpdatedAt));
        node.SetShowLanguageBadge(SelectedLanguageFilter is null);
    }

    private void DetachEditor()
    {
        _editor?.Detach();
        _editor = null;
    }

    private static async Task<string> ReadImportTextAsync(string path)
    {
        var info = new FileInfo(path);
        if (info.Length > TypingLimits.MaxTextFileBytes)
        {
            throw new InvalidTypingTextException("Файл не должен превышать 256 КБ.");
        }

        return await File.ReadAllTextAsync(path);
    }
}
