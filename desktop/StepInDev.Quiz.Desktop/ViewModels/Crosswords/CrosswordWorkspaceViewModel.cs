using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class CrosswordWorkspaceViewModel : LibraryWorkspaceViewModel
{
    private CrosswordDetailsViewModel? _selectedDetails;
    private IReadOnlyList<BuiltInCrossword> _builtInCrosswords = [];

    public CrosswordWorkspaceViewModel(MainViewModel shell)
        : base(shell)
    {
    }

    protected override string ItemKindSingular => "кроссворд";

    protected override string ItemKindPlural => "кроссворды";

    public override string CustomSectionTitle => "МОИ КРОССВОРДЫ";

    public override string EmptyCustomText => "Пока нет своих кроссвордов";

    public override bool HasBuiltInCatalog => true;

    protected override Guid? OpenedItemId => SelectedDetails is { IsCustom: true } details ? details.Id : null;

    protected override LibraryTarget OpenedTarget => ResolveOpenedTarget();

    private LibraryTarget ResolveOpenedTarget()
    {
        if (SelectedDetails is { IsCustom: true } custom)
        {
            return LibraryTarget.CustomItem(custom.Id);
        }

        if (SelectedDetails is { IsBuiltIn: true, BuiltInId: { } builtInId })
        {
            return LibraryTarget.BuiltInItem(builtInId);
        }

        return LibraryTarget.None;
    }

    public CrosswordDetailsViewModel? SelectedDetails
    {
        get => _selectedDetails;
        private set
        {
            if (ReferenceEquals(_selectedDetails, value))
            {
                return;
            }

            if (_selectedDetails is not null)
            {
                _selectedDetails.PropertyChanged -= OnDetailsPropertyChanged;
                _selectedDetails.Detach();
            }

            _selectedDetails = value;
            OnPropertyChanged();
            if (_selectedDetails is not null)
            {
                _selectedDetails.PropertyChanged += OnDetailsPropertyChanged;
            }
        }
    }

    private void OnDetailsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Code only changes on «Сменить код», which the service saves with a new UpdatedAt.
        if (e.PropertyName == nameof(CrosswordDetailsViewModel.Code)
            && sender is CrosswordDetailsViewModel { IsCustom: true } details
            && FindItemNode(details.Id) is CrosswordNodeViewModel node)
        {
            node.UpdateCode(details.Code);
            MarkItemUpdated(node);
        }
    }

    /// <summary>Details save hook: shows «Сохранено» and refreshes the saved crossword row's «Изменён» date.</summary>
    internal void MarkCrosswordSaved(Guid crosswordId)
    {
        Shell.MarkSaved();
        if (FindItemNode(crosswordId) is { } node)
        {
            MarkItemUpdated(node);
        }
    }

    public bool IsSingleCrosswordSelected => IsSingleItemSelected;

    internal Func<Guid?, CrosswordDetails?, Task<Guid?>>? ShowCrosswordWindowAsync { get; set; }

    internal Func<string, Task<string?>>? PickSaveDocxPathAsync { get; set; }

    internal void AttachDetailsForTests(CrosswordDetailsViewModel details)
    {
        ArgumentNullException.ThrowIfNull(details);
        SelectedDetails = details;
    }

    public override async Task EnsureCurrentSavedAsync()
    {
        if (SelectedDetails is null)
        {
            return;
        }

        await SelectedDetails.SaveQuietAsync();
    }

    protected override async Task<IReadOnlyList<(Guid Id, string Name)>> ListFoldersAsync()
    {
        var folders = await Shell.Services.For<ICrosswordFolderService>().UseAsync(service => service.List());
        return folders.Select(folder => (folder.Id, folder.Name)).ToList();
    }

    protected override async Task<IReadOnlyList<LibraryItemNodeViewModel>> ListItemNodesAsync()
    {
        if (_builtInCrosswords.Count == 0)
        {
            _builtInCrosswords = await Shell.Services.For<IBuiltInCrosswords>()
                .UseAsync(catalog => Task.FromResult(catalog.All));
        }

        var items = await Shell.Services.For<ICrosswordService>().UseAsync(service => service.ListLibrary());
        return items.Select(item => (LibraryItemNodeViewModel)new CrosswordNodeViewModel(item)).ToList();
    }

    protected override Task MoveItemCoreAsync(Guid itemId, Guid? folderId) =>
        Shell.Services.For<ICrosswordService>().UseAsync(service => service.MoveToFolder(itemId, folderId));

    protected override Task<Guid> CreateFolderCoreAsync(string name) =>
        Shell.Services.For<ICrosswordFolderService>().UseAsync(service => service.Create(name));

    protected override Task RenameFolderCoreAsync(Guid folderId, string name) =>
        Shell.Services.For<ICrosswordFolderService>().UseAsync(service => service.Rename(folderId, name));

    protected override Task DeleteFolderCoreAsync(Guid folderId) =>
        Shell.Services.For<ICrosswordFolderService>().UseAsync(service => service.Delete(folderId));

    protected override Task DeleteItemCoreAsync(Guid itemId) =>
        Shell.Services.For<ICrosswordService>().UseAsync(service => service.Delete(itemId));

    protected override Task OpenItemAsync(Guid itemId, int navigationVersion) =>
        OpenCrosswordAsync(itemId, navigationVersion);

    protected override Task OpenBuiltInItemAsync(string builtInId, int navigationVersion)
    {
        if (!IsNavigationCurrent(navigationVersion))
        {
            return Task.CompletedTask;
        }

        var builtIn = BuiltInCrossword(builtInId)
            ?? (FindBuiltInNode(builtInId) as CrosswordBuiltInItemNodeViewModel)?.Crossword;
        if (builtIn is null)
        {
            throw new InvalidOperationException("Встроенный кроссворд не найден.");
        }

        SelectedDetails = new CrosswordDetailsViewModel(Shell, this, builtIn);
        return Task.CompletedTask;
    }

    protected override (IReadOnlyList<ViewModelBase> Roots, int ItemCount) BuildBuiltInProjection(
        IReadOnlyDictionary<string, bool> groupExpanded,
        bool isSearching,
        string searchText) =>
        CrosswordBuiltInProjection.Build(_builtInCrosswords, searchText, groupExpanded, isSearching);

    protected override void ClearOpenedItem()
    {
        SelectedDetails = null;
        Shell.ResetSaveStatus();
    }

    protected override void CancelOpenedItemPendingSave() => SelectedDetails?.Detach();

    protected override void ResumeOpenedItemPendingSave() => SelectedDetails?.ResumeAutosave();

    protected override IReadOnlyList<Guid> ReadCollapsedFolderIds(UiPreferences preferences) =>
        preferences.CrosswordCollapsedFolderIds ?? [];

    protected override UiPreferences WithCollapsedFolderIds(UiPreferences current, IReadOnlyList<Guid> ids) =>
        current with { CrosswordCollapsedFolderIds = ids };

    protected override LibrarySortOrder ReadSortOrder(UiPreferences preferences) => preferences.CrosswordSortOrder;

    protected override UiPreferences WithSortOrder(UiPreferences current, LibrarySortOrder order) =>
        current with { CrosswordSortOrder = order };

    protected override void NotifySelectionDependentCommandsChanged()
    {
        base.NotifySelectionDependentCommandsChanged();
        OnPropertyChanged(nameof(IsSingleCrosswordSelected));
        ExportPackageCommand.NotifyCanExecuteChanged();
        ExportDocxCommand.NotifyCanExecuteChanged();
        EditCrosswordCommand.NotifyCanExecuteChanged();
    }

    private async Task OpenCrosswordAsync(Guid crosswordId, int navigationVersion)
    {
        var details = await Shell.Services.For<ICrosswordService>().UseAsync(service => service.GetById(crosswordId));
        if (!IsNavigationCurrent(navigationVersion))
        {
            return;
        }

        SelectedDetails = new CrosswordDetailsViewModel(Shell, this, details);
    }

    [RelayCommand]
    private async Task NewCrosswordAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var folderId = ResolveTargetFolderId();
            var id = await OpenCrosswordWindowAsync(folderId, existing: null);
            if (id is not Guid crosswordId)
            {
                return;
            }

            var version = await RebuildTreeAsync(
                selectTarget: LibraryTarget.CustomItem(crosswordId),
                expandSelectedParent: true);
            await OpenCrosswordAsync(crosswordId, version);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task ImportPackageAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var path = await ShellDialogs.PickOpenCrosswordPackagePathAsync();
            if (path is null)
            {
                return;
            }

            await using var stream = File.OpenRead(path);
            var (document, analysis) = await Shell.Services.For<ICrosswordPackageService>().UseAsync(async service =>
            {
                var doc = service.Read(stream);
                var resultAnalysis = await service.AnalyzeImport(doc);
                return (doc, resultAnalysis);
            });
            var selection = await ShellDialogs.ShowImportCrosswordPackageAsync(document, analysis);
            if (selection is null)
            {
                return;
            }

            var result = await Shell.Services.For<ICrosswordPackageService>().UseAsync(service =>
                service.Import(document, selection));
            var firstId = result.CrosswordIds.Count > 0 ? result.CrosswordIds[0] : (Guid?)null;
            var version = await RebuildTreeAsync(
                selectTarget: firstId is Guid selectedId
                    ? LibraryTarget.CustomItem(selectedId)
                    : LibraryTarget.None,
                expandSelectedParent: true);
            if (firstId is Guid crosswordId)
            {
                await OpenCrosswordAsync(crosswordId, version);
            }

            NotifySuccess(ImportPackageViewModel.FormatSuccessMessage(
                result.CrosswordIds.Count,
                result.OverwrittenCount,
                result.FolderNames.Count));
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanExportPackage))]
    private async Task ExportPackageAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var (crosswordIds, folderNames) = ResolveExportSet();
            if (crosswordIds.Count == 0 && folderNames.Count == 0)
            {
                return;
            }

            var path = await ShellDialogs.PickSaveCrosswordPackagePathAsync(SuggestExportFileName());
            if (path is null)
            {
                return;
            }

            var bytes = await Shell.Services.For<ICrosswordPackageService>().UseAsync(service =>
                service.Export(crosswordIds, folderNames));
            await File.WriteAllBytesAsync(path, bytes);
            NotifySuccess($"Экспортировано: {crosswordIds.Count}");
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanExportDocx))]
    private async Task ExportDocxAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var crossword = GetSingleSelectedCrossword();
            if (crossword is null)
            {
                return;
            }

            var details = await Shell.Services.For<ICrosswordService>().UseAsync(service => service.GetById(crossword.Id));
            await ExportDocxCoreAsync(details.Title, details.Layout);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task ExportBuiltInDocxAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            if (ResolveSelectedBuiltIn() is not { } builtIn)
            {
                return;
            }

            await ExportDocxCoreAsync(builtIn.Title, builtIn.Layout);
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
            if (ResolveSelectedBuiltIn() is not { } builtIn)
            {
                return;
            }

            var id = await Shell.Services.For<ICrosswordService>().UseAsync(service =>
                service.DuplicateBuiltIn(builtIn.Id, folderId: null));
            var version = await RebuildTreeAsync(
                selectTarget: LibraryTarget.CustomItem(id),
                expandSelectedParent: true);
            await OpenCrosswordAsync(id, version);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    private async Task ExportDocxCoreAsync(string title, Domain.Crosswords.CrosswordLayout layout)
    {
        var displayTitle = Domain.Crosswords.CrosswordText.DisplayTitle(title);
        var suggestedName = SanitizeFileName(displayTitle, "crossword") + ".docx";
        var path = PickSaveDocxPathAsync is not null
            ? await PickSaveDocxPathAsync(suggestedName)
            : await ShellDialogs.PickSaveDocxPathAsync(suggestedName);
        if (path is null)
        {
            return;
        }

        var bytes = CrosswordDocxWriter.Write(layout, title);
        await File.WriteAllBytesAsync(path, bytes);
        NotifySuccess($"Экспортировано в Word: «{displayTitle}»");
    }

    [RelayCommand(CanExecute = nameof(CanEditCrossword))]
    private async Task EditCrosswordAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var crossword = GetSingleSelectedCrossword();
            if (crossword is null)
            {
                return;
            }

            var details = await Shell.Services.For<ICrosswordService>().UseAsync(service => service.GetById(crossword.Id));
            var id = await OpenCrosswordWindowAsync(details.FolderId, details);
            if (id is not Guid crosswordId)
            {
                return;
            }

            var version = await RebuildTreeAsync(
                selectTarget: LibraryTarget.CustomItem(crosswordId),
                expandSelectedParent: true);
            await OpenCrosswordAsync(crosswordId, version);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    private bool CanExportPackage()
    {
        var (crosswordIds, folderNames) = ResolveExportSet();
        return crosswordIds.Count > 0 || folderNames.Count > 0;
    }

    private bool CanExportDocx() => GetSingleSelectedCrossword() is not null;

    private bool CanEditCrossword() => GetSingleSelectedCrossword() is not null;

    private Task<Guid?> OpenCrosswordWindowAsync(Guid? folderId, CrosswordDetails? existing) =>
        ShowCrosswordWindowAsync is not null
            ? ShowCrosswordWindowAsync(folderId, existing)
            : Shell.ShowCrosswordGeneratorAsync(folderId, existing);

    private BuiltInCrossword? ResolveSelectedBuiltIn()
    {
        if (SelectedBuiltInNode is CrosswordBuiltInItemNodeViewModel selected)
        {
            return selected.Crossword;
        }

        if (ActiveTarget is { Kind: LibraryTargetKind.BuiltInItem, Key: { } key }
            && BuiltInCrossword(key) is { } fromTarget)
        {
            return fromTarget;
        }

        return SelectedDetails is { IsBuiltIn: true, BuiltInId: { } builtInId }
            ? BuiltInCrossword(builtInId)
            : null;
    }

    private BuiltInCrossword? BuiltInCrossword(string id) =>
        _builtInCrosswords.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.Ordinal));

    private CrosswordNodeViewModel? GetSingleSelectedCrossword() =>
        GetSingleSelectedItem() as CrosswordNodeViewModel;

    private string SuggestExportFileName() =>
        SuggestExportFileName("crossword", ".sidcross", "crosswords.sidcross");
}
