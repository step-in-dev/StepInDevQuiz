using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class EditorTestHost : IDisposable
{
    private readonly ServiceProvider _provider;

    public EditorTestHost(QuizContent? seed = null)
    {
        QuizService = new FakeQuizService();
        Folders = new FakeQuizFolderService();
        CrosswordService = new FakeCrosswordService();
        CrosswordFolders = new FakeCrosswordFolderService();
        CrosswordPackage = new FakeCrosswordPackageService();
        UiPreferences = new FakeUiPreferencesStore();
        Images = new FakeQuizImageService();
        MarkScales = new FakeMarkScaleService(FakeMarkScaleService.Starter());
        GenerationPreferences = new FakeGenerationPreferencesStore();
        var content = seed ?? QuizContentFixtures.SingleChoiceQuiz();
        QuizService.Seed(content);
        Seed = content;

        var services = new ServiceCollection();
        services.AddScoped<IQuizService>(_ => QuizService);
        services.AddScoped<IQuizFolderService>(_ => Folders);
        services.AddScoped<ICrosswordService>(_ => CrosswordService);
        services.AddScoped<ICrosswordFolderService>(_ => CrosswordFolders);
        services.AddScoped<ICrosswordPackageService>(_ => CrosswordPackage);
        services.AddScoped<IQuizImageService>(_ => Images);
        services.AddScoped<IGenerationPreferencesStore>(_ => GenerationPreferences);
        services.AddSingleton<IUiPreferencesStore>(_ => UiPreferences);
        services.AddSingleton<IMarkScaleService>(_ => MarkScales);
        _provider = services.BuildServiceProvider();

        Shell = new MainViewModel();
        Shell.AttachServicesForTests(_provider);
        Shell.MarkScales = [FakeMarkScaleService.Starter()];
        Notifier = new RecordingUserNotifier();
        Shell.Notifier = Notifier;

        Workspace = new QuizWorkspaceViewModel(Shell);
        Editor = new QuizEditorViewModel(Shell, Workspace, content);
        Workspace.AttachEditorForTests(Editor);
    }

    public FakeQuizService QuizService { get; }

    public FakeQuizFolderService Folders { get; }

    public FakeCrosswordService CrosswordService { get; }

    public FakeCrosswordFolderService CrosswordFolders { get; }

    public FakeCrosswordPackageService CrosswordPackage { get; }

    public FakeQuizImageService Images { get; }

    public FakeUiPreferencesStore UiPreferences { get; }

    public FakeMarkScaleService MarkScales { get; }

    public FakeGenerationPreferencesStore GenerationPreferences { get; }

    public QuizContent Seed { get; }

    public MainViewModel Shell { get; }

    public RecordingUserNotifier Notifier { get; }

    public QuizWorkspaceViewModel Workspace { get; }

    public QuizEditorViewModel Editor { get; }

    public void Dispose()
    {
        Workspace.AttemptsPanel.Dispose();
        _provider.Dispose();
    }
}
