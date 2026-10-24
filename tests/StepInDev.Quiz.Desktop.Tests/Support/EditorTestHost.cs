using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class EditorTestHost : IDisposable
{
    private readonly ServiceProvider _provider;

    public EditorTestHost(QuizDraft? draft = null)
    {
        Drafts = new FakeQuizDraftService();
        Folders = new FakeQuizFolderService();
        UiPreferences = new FakeUiPreferencesStore();
        var seed = draft ?? QuizDraftFixtures.SingleChoiceQuiz();
        Drafts.Seed(seed);
        Draft = seed;

        var services = new ServiceCollection();
        services.AddScoped<IQuizDraftService>(_ => Drafts);
        services.AddScoped<IQuizFolderService>(_ => Folders);
        services.AddSingleton<IUiPreferencesStore>(_ => UiPreferences);
        _provider = services.BuildServiceProvider();

        Shell = new MainViewModel();
        Shell.AttachServicesForTests(_provider);
        Notifier = new RecordingUserNotifier();
        Shell.Notifier = Notifier;

        Workspace = new QuizWorkspaceViewModel(Shell);
        Editor = new QuizEditorViewModel(Shell, Workspace, seed);
        Workspace.AttachEditorForTests(Editor);
    }

    public FakeQuizDraftService Drafts { get; }

    public FakeQuizFolderService Folders { get; }

    public FakeUiPreferencesStore UiPreferences { get; }

    public QuizDraft Draft { get; }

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
