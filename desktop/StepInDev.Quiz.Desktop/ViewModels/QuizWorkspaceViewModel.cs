using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class QuizWorkspaceViewModel : LibraryWorkspaceViewModel
{
    private readonly Dictionary<Guid, QuizEditHistory> _editHistories = [];
    private QuizEditorViewModel? _selectedEditor;
    private QuestionContent? _copiedQuestion;

    public QuizWorkspaceViewModel(MainViewModel shell)
        : base(shell)
    {
        AttemptsPanel = new QuizAttemptsPanelViewModel(shell, () => SelectedEditor);
    }

    public QuizAttemptsPanelViewModel AttemptsPanel { get; }

    protected override string ItemKindSingular => "тест";

    protected override string ItemKindPlural => "тесты";

    protected override Guid? OpenedItemId => SelectedEditor?.Id;

    public QuizEditHistory GetOrCreateEditHistory(QuizContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (_editHistories.TryGetValue(content.Id, out var existing))
        {
            if (!QuizEditHistory.SameEditableContent(existing.Tip, content))
            {
                existing.ResetTo(content);
            }

            return existing;
        }

        var history = new QuizEditHistory(content);
        _editHistories[content.Id] = history;
        return history;
    }

    public void DiscardEditHistory(Guid quizId) => _editHistories.Remove(quizId);

    public void DiscardEditHistories(IEnumerable<Guid> quizIds)
    {
        foreach (var quizId in quizIds)
        {
            _editHistories.Remove(quizId);
        }
    }

    public bool HasCopiedQuestion => _copiedQuestion is not null;

    public string CopiedQuestionPreview { get; private set; } = string.Empty;

    public QuestionContent? CopiedQuestion => _copiedQuestion;

    public void SetCopiedQuestion(QuestionContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        _copiedQuestion = content;
        CopiedQuestionPreview = QuestionClipboard.FormatPreview(content);
        OnPropertyChanged(nameof(HasCopiedQuestion));
        OnPropertyChanged(nameof(CopiedQuestionPreview));
        SelectedEditor?.NotifyPasteAvailabilityChanged();
    }

    public bool IsSingleQuizSelected => IsSingleItemSelected;

    /// <summary>
    /// Test seam (pair with <see cref="MainViewModel.AttachServicesForTests"/>):
    /// attach an editor as <see cref="SelectedEditor"/> so clipboard paste CanExecute updates
    /// without opening a quiz via the workspace tree.
    /// </summary>
    internal void AttachEditorForTests(QuizEditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        SelectedEditor = editor;
    }

    public QuizEditorViewModel? SelectedEditor
    {
        get => _selectedEditor;
        private set
        {
            if (ReferenceEquals(_selectedEditor, value))
            {
                return;
            }

            if (_selectedEditor is not null)
            {
                _selectedEditor.TitleChanged -= OnEditorTitleChanged;
                _selectedEditor.Detach();
            }

            _selectedEditor = value;
            OnPropertyChanged();

            if (_selectedEditor is not null)
            {
                _selectedEditor.TitleChanged += OnEditorTitleChanged;
                _selectedEditor.NotifyPasteAvailabilityChanged();
            }

            AttemptsPanel.NotifySelectedEditorChanged();
        }
    }

    [ObservableProperty]
    public partial bool IsResultsTabSelected { get; set; }

    public async Task SelectQuizAsync(Guid quizId)
    {
        await EnsureCurrentSavedAsync();
        await RebuildTreeAsync(selectItemId: quizId, expandSelectedParent: true);
        await OpenQuizAsync(quizId);
    }

    public override async Task EnsureCurrentSavedAsync()
    {
        if (SelectedEditor is null)
        {
            return;
        }

        await SelectedEditor.SaveQuietAsync();
        SyncSelectedNodeTitle();
    }

    protected override async Task<IReadOnlyList<(Guid Id, string Name)>> ListFoldersAsync()
    {
        var folders = await Shell.Services.For<IQuizFolderService>().UseAsync(service => service.List());
        return folders.Select(folder => (folder.Id, folder.Name)).ToList();
    }

    protected override async Task<IReadOnlyList<LibraryItemNodeViewModel>> ListItemNodesAsync()
    {
        var quizzes = await Shell.Services.For<IQuizService>().UseAsync(service => service.ListLibrary());
        return quizzes.Select(quiz => (LibraryItemNodeViewModel)new QuizNodeViewModel(quiz)).ToList();
    }

    protected override Task MoveItemCoreAsync(Guid itemId, Guid? folderId) =>
        Shell.Services.For<IQuizService>().UseAsync(service => service.MoveToFolder(itemId, folderId));

    protected override Task<Guid> CreateFolderCoreAsync(string name) =>
        Shell.Services.For<IQuizFolderService>().UseAsync(service => service.Create(name));

    protected override Task RenameFolderCoreAsync(Guid folderId, string name) =>
        Shell.Services.For<IQuizFolderService>().UseAsync(service => service.Rename(folderId, name));

    protected override Task DeleteFolderCoreAsync(Guid folderId) =>
        Shell.Services.For<IQuizFolderService>().UseAsync(service => service.Delete(folderId));

    protected override Task DeleteItemCoreAsync(Guid itemId) =>
        Shell.Services.For<IQuizService>().UseAsync(service => service.Delete(itemId));

    protected override Task OpenItemAsync(Guid itemId) => OpenQuizAsync(itemId);

    protected override void ClearOpenedItem() => SelectedEditor = null;

    protected override IReadOnlyList<Guid> ReadCollapsedFolderIds(UiPreferences preferences) =>
        preferences.QuizCollapsedFolderIds ?? [];

    protected override UiPreferences WithCollapsedFolderIds(UiPreferences current, IReadOnlyList<Guid> ids) =>
        current with { QuizCollapsedFolderIds = ids };

    protected override void OnItemsDeleted(IReadOnlyList<Guid> itemIds, IReadOnlyList<Guid> folderIds) =>
        DiscardEditHistories(itemIds);

    protected override void NotifySelectionDependentCommandsChanged()
    {
        base.NotifySelectionDependentCommandsChanged();
        OnPropertyChanged(nameof(IsSingleQuizSelected));
        ExportPackageCommand.NotifyCanExecuteChanged();
        ExportDocxCommand.NotifyCanExecuteChanged();
        CreateVariantCommand.NotifyCanExecuteChanged();
    }

    private async Task OpenQuizAsync(Guid quizId)
    {
        var content = await Shell.Services.For<IQuizService>().UseAsync(service => service.GetById(quizId));
        if (!IsSelectedItem(quizId))
        {
            return;
        }

        SelectedEditor = new QuizEditorViewModel(Shell, this, content);
    }

    private void OnEditorTitleChanged(object? sender, EventArgs e) => SyncSelectedNodeTitle();

    private void SyncSelectedNodeTitle()
    {
        if (SelectedEditor is null)
        {
            return;
        }

        UpdateItemTitleAndReorder(SelectedEditor.Id, SelectedEditor.Title);
    }

    /// <summary>
    /// Prefer the questions editor after create/generate; tree switches keep the current tab.
    /// </summary>
    public void ShowQuestionsTab() => IsResultsTabSelected = false;

    [RelayCommand]
    private async Task NewQuizAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var folderId = ResolveTargetFolderId();
            var id = await Shell.Services.For<IQuizService>().UseAsync(service => service.Create(folderId));
            ShowQuestionsTab();
            await RebuildTreeAsync(selectItemId: id, expandSelectedParent: true);
            await OpenQuizAsync(id);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand]
    private async Task GenerateQuizAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            await Shell.ShowGenerateQuizAsync();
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
            var (quizIds, folderNames) = ResolveExportSet();
            if (quizIds.Count == 0 && folderNames.Count == 0)
            {
                return;
            }

            var path = await ShellDialogs.PickSavePackagePathAsync(SuggestExportFileName());
            if (path is null)
            {
                return;
            }

            var bytes = await Shell.Services.For<IQuizPackageService>().UseAsync(service => service.Export(quizIds, folderNames));
            await File.WriteAllBytesAsync(path, bytes);
            NotifySuccess($"Экспортировано: {quizIds.Count}");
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
            var quiz = GetSingleSelectedQuiz();
            if (quiz is null)
            {
                return;
            }

            var path = await ShellDialogs.PickSaveDocxPathAsync(SuggestDocxFileName(quiz));
            if (path is null)
            {
                return;
            }

            var bytes = await Shell.Services.For<IQuizDocxExportService>().UseAsync(service => service.Export(quiz.Id));
            await File.WriteAllBytesAsync(path, bytes);
            NotifySuccess($"Экспортировано в Word: «{quiz.DisplayTitle}»");
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanCreateVariant))]
    private async Task CreateVariantAsync()
    {
        try
        {
            await EnsureCurrentSavedAsync();
            var quiz = GetSingleSelectedQuiz();
            if (quiz is null)
            {
                return;
            }

            await Shell.ShowCreateVariantAsync(quiz.Id, quiz.DisplayTitle);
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
            var path = await ShellDialogs.PickOpenPackagePathAsync();
            if (path is null)
            {
                return;
            }

            await using var stream = File.OpenRead(path);
            var document = await Shell.Services.For<IQuizPackageService>().UseAsync(service =>
                Task.FromResult(service.Read(stream)));
            var selection = await ShellDialogs.ShowImportPackageAsync(document);
            if (selection is null)
            {
                return;
            }

            var result = await Shell.Services.For<IQuizPackageService>().UseAsync(service => service.Import(document, selection));
            var firstQuizId = result.QuizIds.Count > 0 ? result.QuizIds[0] : (Guid?)null;
            await RebuildTreeAsync(selectItemId: firstQuizId, expandSelectedParent: true);
            if (firstQuizId is Guid quizId)
            {
                await OpenQuizAsync(quizId);
            }

            NotifySuccess($"Импортировано: {result.QuizIds.Count}");
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
        }
    }

    private bool CanExportPackage()
    {
        var (quizIds, folderNames) = ResolveExportSet();
        return quizIds.Count > 0 || folderNames.Count > 0;
    }

    private bool CanExportDocx() => GetSingleSelectedQuiz() is not null;

    private bool CanCreateVariant() => GetSingleSelectedQuiz() is not null;

    private QuizNodeViewModel? GetSingleSelectedQuiz() => GetSingleSelectedItem() as QuizNodeViewModel;

    private (IReadOnlyList<Guid> QuizIds, IReadOnlyList<string> FolderNames) ResolveExportSet()
    {
        var quizIds = new HashSet<Guid>();
        var folderNames = new List<string>();

        foreach (var node in EffectiveSelectedNodes)
        {
            switch (node)
            {
                case QuizNodeViewModel quiz:
                    quizIds.Add(quiz.Id);
                    break;
                case LibraryFolderNodeViewModel folder:
                    folderNames.Add(folder.Name);
                    foreach (var nested in folder.Items)
                    {
                        quizIds.Add(nested.Id);
                    }

                    break;
            }
        }

        return (quizIds.ToList(), folderNames.Distinct(StringComparer.Ordinal).ToList());
    }

    private string SuggestExportFileName()
    {
        var selected = EffectiveSelectedNodes;
        if (selected.Count == 1 && selected[0] is QuizNodeViewModel quiz)
        {
            return SanitizeFileName(quiz.DisplayTitle, "quiz") + ".sidquiz";
        }

        if (selected.Count == 1 && selected[0] is LibraryFolderNodeViewModel folder)
        {
            return SanitizeFileName(folder.Name, "quiz") + ".sidquiz";
        }

        return "quizzes.sidquiz";
    }

    private static string SuggestDocxFileName(QuizNodeViewModel quiz) =>
        SanitizeFileName(quiz.DisplayTitle, "quiz") + ".docx";
}
