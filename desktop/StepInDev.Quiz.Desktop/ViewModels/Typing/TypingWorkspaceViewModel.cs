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

    public TypingWorkspaceViewModel(MainViewModel shell) : base(shell)
    {
        AttemptsPanel = new TypingAttemptsPanelViewModel(shell, () => _editor);
    }

    public TypingAttemptsPanelViewModel AttemptsPanel { get; }

    public override bool SupportsLastAttemptSort => true;

    internal TypingTextEditorViewModel? Editor => _editor;

    internal Func<Task<string?>>? PickOpenTxtPathAsync { get; set; }
    internal Func<string, Task<string?>>? PickSaveTxtPathAsync { get; set; }

    public bool IsCatalogSelected => ActiveTarget == CatalogTarget;

    [ObservableProperty]
    public partial ViewModelBase? SelectedRightPane { get; set; }

    [ObservableProperty]
    public partial bool IsResultsTabSelected { get; set; }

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

    protected override async Task AfterDeleteAsync()
    {
        if (_catalog is not null && ReferenceEquals(SelectedRightPane, _catalog))
        {
            await _catalog.RefreshCountsAsync();
        }
    }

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
        AttemptsPanel.NotifySelectedEditorChanged();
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
        AttemptsPanel.NotifySelectedEditorChanged();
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
        AttemptsPanel.NotifySelectedEditorChanged();
    }

    protected override void OnActiveTargetChanged() => OnPropertyChanged(nameof(IsCatalogSelected));

    protected override void ClearOpenedItem()
    {
        DetachEditor();
        _catalog?.Detach();
        SelectedRightPane = null;
        AttemptsPanel.NotifySelectedEditorChanged();
        Shell.ResetSaveStatus();
    }

    protected override void CancelOpenedItemPendingSave() => _editor?.CancelPendingSave();

    protected override void ResumeOpenedItemPendingSave() => _editor?.ResumeAutosave();

    protected override IReadOnlyList<Guid> ReadCollapsedFolderIds(UiPreferences preferences) =>
        preferences.TypingCollapsedFolderIds ?? [];

    protected override UiPreferences WithCollapsedFolderIds(UiPreferences current, IReadOnlyList<Guid> ids) =>
        current with { TypingCollapsedFolderIds = ids };

    protected override LibrarySortOrder ReadSortOrder(UiPreferences preferences) => preferences.TypingSortOrder;

    protected override UiPreferences WithSortOrder(UiPreferences current, LibrarySortOrder order) =>
        current with { TypingSortOrder = order };

    protected override (IReadOnlyList<ViewModelBase> Roots, int ItemCount) BuildBuiltInProjection(
        IReadOnlyDictionary<string, bool> groupExpanded,
        bool isSearching,
        string searchText) =>
        TypingBuiltInProjection.Build(_builtInTexts, searchText, groupExpanded, isSearching);

    internal void SyncTextLastAttemptAt(Guid textId, DateTimeOffset? lastAttemptAt)
    {
        if (FindItemNode(textId) is not TypingTextNodeViewModel node
            || !node.UpdateLastAttemptAt(lastAttemptAt))
        {
            return;
        }

        if (SortOrder == LibrarySortOrder.LastAttemptNewest)
        {
            ReorderItemNode(node);
        }
    }

    internal void MarkTextSaved(Guid textId)
    {
        Shell.MarkSaved();
        if (_editor is not { IsCustom: true } editor || editor.Id != textId
            || FindItemNode(textId) is not TypingTextNodeViewModel node)
        {
            return;
        }

        node.UpdateFromEditor(editor);
        MarkItemUpdated(node);
        if (!IsDateGrouped && HasSearchText)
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
        node.UpdateFromEditor(editor);
        if (titleChanged && SortOrder == LibrarySortOrder.Title)
        {
            ReorderItemNode(node);
        }
    }

    [RelayCommand]
    private Task SelectCatalogAsync() => NavigateToAsync(CatalogTarget);

    [RelayCommand]
    private async Task NewTextAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var folderId = ResolveTargetFolderId();
            var id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.Create(string.Empty, TypingLanguage.Ru, string.Empty, folderId));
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

            var rawBody = await TypingTxtExport.ReadAsync(path);
            var language = TypingLanguageDetector.TryDetectLanguage(rawBody, out var detected)
                ? detected
                : TypingLanguage.Ru;
            var normalized = TypingTextNormalizer.NormalizeForKeyboard(rawBody, language);

            var title = Path.GetFileNameWithoutExtension(path).Trim();
            if (title.Length > TypingLimits.MaxTitleLength)
            {
                title = title[..TypingLimits.MaxTitleLength].TrimEnd();
            }

            var folderId = ResolveTargetFolderId();
            var id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.Create(title, language, normalized, folderId));
            await OpenCreatedCustomAsync(id);
            if (!string.Equals(normalized, rawBody, StringComparison.Ordinal))
            {
                var badge = TypingUiCopy.LanguageBadge(language);
                var hasRemaining = TypingTextNormalizer.FindOffLayoutChars(normalized, language).Count > 0;
                NotifySuccess(hasRemaining
                    ? $"Текст импортирован ({badge}) — в тексте есть символы вне раскладки"
                    : $"Текст импортирован и подготовлен для клавиатуры ({badge})");
            }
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
            if (ResolveDuplicateBuiltIn() is not { } sourceId)
            {
                return;
            }

            var id = await Shell.Services.For<ITypingTextService>().UseAsync(service =>
                service.DuplicateBuiltIn(sourceId, folderId: null));
            await OpenCreatedCustomAsync(id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    private string? ResolveDuplicateBuiltIn()
    {
        if (SelectedBuiltInNode is TypingBuiltInItemNodeViewModel selected)
        {
            return selected.Id;
        }

        if (ActiveTarget is { Kind: LibraryTargetKind.BuiltInItem, Key: { } key }
            && BuiltInText(key) is { } fromTarget)
        {
            return fromTarget.Id;
        }

        return _editor is { IsBuiltIn: true, BuiltInId: { } editorId } ? editorId : null;
    }

    private BuiltInTypingText? BuiltInText(string id) =>
        _builtInTexts.FirstOrDefault(text => text.Id == id);

    internal Task OpenCustomAsync(Guid id) => NavigateToAsync(LibraryTarget.CustomItem(id));

    private async Task OpenCreatedCustomAsync(Guid id)
    {
        IsResultsTabSelected = false;
        var version = await RebuildTreeAsync(
            selectTarget: LibraryTarget.CustomItem(id),
            expandSelectedParent: true);
        await OpenItemAsync(id, version);
    }

    private void DetachEditor()
    {
        _editor?.Detach();
        _editor = null;
    }
}
