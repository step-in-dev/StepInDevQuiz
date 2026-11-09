using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class EditorTestHost : IDisposable
{
    private readonly ServiceProvider _provider;

    public EditorTestHost(QuizContent? seed = null)
    {
        QuizService = new FakeQuizService();
        Folders = new FakeQuizFolderService();
        UiPreferences = new FakeUiPreferencesStore();
        Images = new FakeQuizImageService();
        MarkScales = new FakeMarkScaleService(FakeMarkScaleService.Starter());
        var content = seed ?? QuizContentFixtures.SingleChoiceQuiz();
        QuizService.Seed(content);
        Seed = content;

        var services = new ServiceCollection();
        services.AddScoped<IQuizService>(_ => QuizService);
        services.AddScoped<IQuizFolderService>(_ => Folders);
        services.AddScoped<IQuizImageService>(_ => Images);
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

    public FakeQuizImageService Images { get; }

    public FakeUiPreferencesStore UiPreferences { get; }

    public FakeMarkScaleService MarkScales { get; }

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
