using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class WorkspaceDialogController
{
    private readonly MainViewModel _shell;

    public WorkspaceDialogController(MainViewModel shell)
    {
        _shell = shell;
    }

    public async Task ShowLlmSettingsAsync(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var viewModel = new LlmSettingsViewModel(_shell);
        var window = new LlmSettingsWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
    }

    public async Task<Guid?> ShowCrosswordGeneratorAsync(
        Guid? folderId,
        CrosswordDetails? existing = null)
    {
        var owner = ShellDialogs.GetOwnerWindow();
        if (owner is null)
        {
            return null;
        }

        var viewModel = new CrosswordViewModel(_shell, folderId, existing);
        var window = new CrosswordWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        viewModel.ConfirmAsync = (title, message) => ShellDialogs.ConfirmAsync(window, title, message);
        viewModel.ShowGenerateWordsDialogAsync = hasExistingText =>
            ShowGenerateCrosswordDialogAsync(
                window,
                CrosswordGenerationMode.WordsAndClues,
                hasExistingText,
                [],
                []);
        viewModel.ShowGenerateCluesDialogAsync = (words, filled) =>
            ShowGenerateCrosswordDialogAsync(
                window,
                CrosswordGenerationMode.CluesOnly,
                hasExistingText: false,
                words,
                filled);
        await window.ShowDialog(owner);
        return viewModel.SavedId;
    }

    public async Task<GeneratedCrosswordWords?> ShowGenerateCrosswordDialogAsync(
        Window owner,
        CrosswordGenerationMode mode,
        bool hasExistingText,
        IReadOnlyList<string> wordsNeedingClue,
        IReadOnlyList<CrosswordEntry> filledEntries)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var viewModel = new GenerateCrosswordViewModel(
            _shell,
            mode,
            hasExistingText,
            wordsNeedingClue,
            filledEntries);
        var window = new GenerateCrosswordWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        ShellDialogs.BindMaterialPickers(viewModel, window);
        viewModel.ShowSettingsAsync = () => ShowLlmSettingsAsync(window);
        GenerationDialogClosing.Bind(window, viewModel.ShouldCancelWindowClose);
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
        return viewModel.Result;
    }

    public async Task ShowCreateVariantAsync(Guid quizId, string sourceTitle)
    {
        var owner = ShellDialogs.GetOwnerWindow();
        if (owner is null)
        {
            return;
        }

        var (imageCount, totalCount) = await CreateVariantViewModel.LoadSourceCountsAsync(_shell.Services, quizId);
        var viewModel = new CreateVariantViewModel(_shell, quizId, sourceTitle, imageCount, totalCount);
        var window = new CreateVariantWindow { DataContext = viewModel };
        viewModel.CloseRequested = window.Close;
        ShellDialogs.BindMaterialPickers(viewModel, window);
        viewModel.ShowSettingsAsync = () => ShowLlmSettingsAsync(window);
        GenerationDialogClosing.Bind(window, viewModel.ShouldCancelWindowClose);
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
    }

    public async Task CreateVariantAndOpenAsync(
        Guid quizId,
        IReadOnlyList<MaterialSelection>? materials = null,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var scope = _shell.Services.CreateScope();
        var settingsStore = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        var variantService = scope.ServiceProvider.GetRequiredService<IQuizVariantService>();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();

        var source = await quizService.GetById(quizId, cancellationToken);
        var library = await quizService.ListLibrary(cancellationToken);
        var folderId = ResolveFolderId(source, library);

        var settings = await settingsStore.Load(cancellationToken);
        var result = await variantService.CreateVariant(
            new QuizVariantRequest(source, materials),
            settings,
            toolProgress,
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        library = await quizService.ListLibrary(cancellationToken);
        var titlesInFolder = library
            .Where(entry => entry.FolderId == folderId)
            .Select(entry => entry.Title)
            .ToList();
        var title = QuizVariantTitle.Next(
            source.Title,
            titlesInFolder,
            source.Questions.Select(question => question.Prompt));

        var id = await quizService.Create(folderId, cancellationToken);
        var existing = await quizService.GetById(id, cancellationToken);
        await quizService.Save(existing with
        {
            Title = title,
            Questions = result.Quiz.Questions,
            Mode = source.Mode,
            TimeLimitMinutes = source.TimeLimitMinutes,
            MarkScaleId = source.MarkScaleId,
            QuestionShuffle = source.QuestionShuffle
        }, cancellationToken);

        _shell.QuizWorkspace.ShowQuestionsTab();
        await _shell.SelectQuizInWorkspaceAsync(id);

        var message = result.CopiedImageQuestions > 0
            ? $"Создан вариант «{title}». Вопросов с изображением без изменений: {result.CopiedImageQuestions}."
            : $"Создан вариант «{title}».";
        _shell.Notifier.Show(message, Avalonia.Controls.Notifications.NotificationType.Success);
    }

    public async Task ShowNewQuizSettingsAsync(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var viewModel = new NewQuizSettingsViewModel(_shell);
        var window = new NewQuizSettingsWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
    }

    public async Task ShowMarkScaleSettingsAsync(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var viewModel = new MarkScaleSettingsViewModel(_shell);
        var window = new MarkScaleSettingsWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        viewModel.ConfirmAsync = (title, message) => ShellDialogs.ConfirmAsync(window, title, message);
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
    }

    public async Task ShowGenerateQuizAsync()
    {
        var owner = ShellDialogs.GetOwnerWindow();
        if (owner is null)
        {
            return;
        }

        var viewModel = new GenerateQuizViewModel(_shell);
        var window = new GenerateQuizWindow
        {
            DataContext = viewModel
        };
        viewModel.CloseRequested = window.Close;
        ShellDialogs.BindMaterialPickers(viewModel, window);
        viewModel.ShowSettingsAsync = () => ShowLlmSettingsAsync(window);
        GenerationDialogClosing.Bind(window, viewModel.ShouldCancelWindowClose);
        await viewModel.LoadAsync();
        await window.ShowDialog(owner);
    }

    public async Task GenerateQuizAndOpenAsync(
        QuizGenerationRequest request,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await _shell.QuizWorkspace.EnsureCurrentSavedAsync();
        var folderId = _shell.QuizWorkspace.GetTargetFolderId();

        cancellationToken.ThrowIfCancellationRequested();

        using var scope = _shell.Services.CreateScope();
        var settingsStore = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        var generation = scope.ServiceProvider.GetRequiredService<IQuizGenerationService>();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();

        var settings = await settingsStore.Load(cancellationToken);
        var generated = await generation.Generate(request, settings, toolProgress, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var id = await quizService.Create(folderId, cancellationToken);
        var existing = await quizService.GetById(id, cancellationToken);
        await quizService.Save(existing with
        {
            Title = generated.Title,
            Questions = generated.Questions
        }, cancellationToken);

        _shell.QuizWorkspace.ShowQuestionsTab();
        await _shell.SelectQuizInWorkspaceAsync(id);
    }

    public async Task<GeneratedCrosswordWords> GenerateCrosswordWordsAsync(
        CrosswordWordsGenerationRequest request,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var scope = _shell.Services.CreateScope();
        var settingsStore = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        var generation = scope.ServiceProvider.GetRequiredService<ICrosswordLlmService>();
        var settings = await settingsStore.Load(cancellationToken);
        return await generation.GenerateWords(request, settings, toolProgress, cancellationToken);
    }

    public async Task<IReadOnlyList<CrosswordEntry>> GenerateCrosswordCluesAsync(
        CrosswordCluesGenerationRequest request,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var scope = _shell.Services.CreateScope();
        var settingsStore = scope.ServiceProvider.GetRequiredService<ILlmSettingsStore>();
        var generation = scope.ServiceProvider.GetRequiredService<ICrosswordLlmService>();
        var settings = await settingsStore.Load(cancellationToken);
        return await generation.GenerateClues(request, settings, toolProgress, cancellationToken);
    }

    private static Guid? ResolveFolderId(QuizContent source, IReadOnlyList<QuizLibraryEntry> library)
    {
        foreach (var entry in library)
        {
            if (entry.Id == source.Id)
            {
                return entry.FolderId;
            }
        }

        return null;
    }
}
