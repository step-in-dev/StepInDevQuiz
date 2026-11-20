using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class CrosswordWorkspaceViewModel : LibraryWorkspaceViewModel
{
    private CrosswordDetailsViewModel? _selectedDetails;

    public CrosswordWorkspaceViewModel(MainViewModel shell)
        : base(shell)
    {
    }

    protected override string ItemKindSingular => "кроссворд";

    protected override string ItemKindPlural => "кроссворды";

    protected override Guid? OpenedItemId => SelectedDetails?.Id;

    public CrosswordDetailsViewModel? SelectedDetails
    {
        get => _selectedDetails;
        private set
        {
            if (ReferenceEquals(_selectedDetails, value))
            {
                return;
            }

            _selectedDetails?.Detach();
            _selectedDetails = value;
            OnPropertyChanged();
        }
    }

    public bool IsSingleCrosswordSelected => IsSingleItemSelected;

    internal Func<string, Task>? CopyTextAsync { get; set; }

    internal void AttachDetailsForTests(CrosswordDetailsViewModel details)
    {
        ArgumentNullException.ThrowIfNull(details);
        SelectedDetails = details;
    }

    public static string FormatWordsAndClues(CrosswordLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);

        return string.Join(
            Environment.NewLine,
            layout.Across
                .OrderBy(placement => placement.Number)
                .Concat(layout.Down.OrderBy(placement => placement.Number))
                .Select(placement => $"{placement.Answer} — {placement.Clue}"));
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

    protected override Task OpenItemAsync(Guid itemId) => OpenCrosswordAsync(itemId);

    protected override void ClearOpenedItem() => SelectedDetails = null;

    protected override IReadOnlyList<Guid> ReadCollapsedFolderIds(UiPreferences preferences) =>
        preferences.CrosswordCollapsedFolderIds ?? [];

    protected override UiPreferences WithCollapsedFolderIds(UiPreferences current, IReadOnlyList<Guid> ids) =>
        current with { CrosswordCollapsedFolderIds = ids };

    protected override void NotifySelectionDependentCommandsChanged()
    {
        base.NotifySelectionDependentCommandsChanged();
        OnPropertyChanged(nameof(IsSingleCrosswordSelected));
        ExportPackageCommand.NotifyCanExecuteChanged();
        ExportDocxCommand.NotifyCanExecuteChanged();
        CopyWordsCommand.NotifyCanExecuteChanged();
    }

    private async Task OpenCrosswordAsync(Guid crosswordId)
    {
        var details = await Shell.Services.For<ICrosswordService>().UseAsync(service => service.GetById(crosswordId));
        if (!IsSelectedItem(crosswordId))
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
            var id = await Shell.ShowCrosswordGeneratorAsync(folderId);
            if (id is not Guid crosswordId)
            {
                return;
            }

            await RebuildTreeAsync(selectItemId: crosswordId, expandSelectedParent: true);
            await OpenCrosswordAsync(crosswordId);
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
            var document = await Shell.Services.For<ICrosswordPackageService>().UseAsync(service =>
                Task.FromResult(service.Read(stream)));
            var selection = await ShellDialogs.ShowImportCrosswordPackageAsync(document);
            if (selection is null)
            {
                return;
            }

            var result = await Shell.Services.For<ICrosswordPackageService>().UseAsync(service =>
                service.Import(document, selection));
            var firstId = result.CrosswordIds.Count > 0 ? result.CrosswordIds[0] : (Guid?)null;
            await RebuildTreeAsync(selectItemId: firstId, expandSelectedParent: true);
            if (firstId is Guid crosswordId)
            {
                await OpenCrosswordAsync(crosswordId);
            }

            NotifySuccess($"Импортировано: {result.CrosswordIds.Count}");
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
            var path = await ShellDialogs.PickSaveDocxPathAsync(
                SanitizeFileName(crossword.DisplayTitle, "crossword") + ".docx");
            if (path is null)
            {
                return;
            }

            var bytes = CrosswordDocxWriter.Write(details.Layout, details.Title);
            await File.WriteAllBytesAsync(path, bytes);
            NotifySuccess($"Экспортировано в Word: «{crossword.DisplayTitle}»");
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanCopyWords))]
    private async Task CopyWordsAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var crossword = GetSingleSelectedCrossword();
            if (crossword is null)
            {
                return;
            }

            var layout = SelectedDetails?.Id == crossword.Id
                ? SelectedDetails.Layout
                : (await Shell.Services.For<ICrosswordService>().UseAsync(service => service.GetById(crossword.Id))).Layout;
            var text = FormatWordsAndClues(layout);
            var copy = CopyTextAsync ?? ShellDialogs.CopyTextToClipboardAsync;
            await copy(text);
            NotifySuccess("Слова и описания скопированы.");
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

    private bool CanCopyWords() => GetSingleSelectedCrossword() is not null;

    private CrosswordNodeViewModel? GetSingleSelectedCrossword() =>
        GetSingleSelectedItem() as CrosswordNodeViewModel;

    private (IReadOnlyList<Guid> CrosswordIds, IReadOnlyList<string> FolderNames) ResolveExportSet()
    {
        var crosswordIds = new HashSet<Guid>();
        var folderNames = new List<string>();

        foreach (var node in EffectiveSelectedNodes)
        {
            switch (node)
            {
                case CrosswordNodeViewModel crossword:
                    crosswordIds.Add(crossword.Id);
                    break;
                case LibraryFolderNodeViewModel folder:
                    folderNames.Add(folder.Name);
                    foreach (var nested in folder.Items)
                    {
                        crosswordIds.Add(nested.Id);
                    }

                    break;
            }
        }

        return (crosswordIds.ToList(), folderNames.Distinct(StringComparer.Ordinal).ToList());
    }

    private string SuggestExportFileName()
    {
        var selected = EffectiveSelectedNodes;
        if (selected.Count == 1 && selected[0] is CrosswordNodeViewModel crossword)
        {
            return SanitizeFileName(crossword.DisplayTitle, "crossword") + ".sidcross";
        }

        if (selected.Count == 1 && selected[0] is LibraryFolderNodeViewModel folder)
        {
            return SanitizeFileName(folder.Name, "crossword") + ".sidcross";
        }

        return "crosswords.sidcross";
    }
}
