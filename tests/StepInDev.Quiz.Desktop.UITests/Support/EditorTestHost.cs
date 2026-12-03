using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal sealed class EditorTestHost : IDisposable
{
    private readonly ServiceProvider _provider;

    public EditorTestHost(QuizContent? seed = null)
    {
        QuizService = new FakeQuizService();
        var content = seed ?? QuizContentFixtures.SingleChoiceQuiz();
        QuizService.Seed(content);
        Seed = content;

        var services = new ServiceCollection();
        services.AddScoped<IQuizService>(_ => QuizService);
        services.AddScoped<IQuizFolderService>(_ => new FakeQuizFolderService());
        services.AddScoped<IQuizImageService>(_ => new FakeQuizImageService());
        services.AddScoped<IGenerationPreferencesStore>(_ => new StubGenerationPreferencesStore());
        services.AddSingleton<IUiPreferencesStore>(_ => new StubUiPreferencesStore());
        services.AddSingleton<IMarkScaleService>(_ => new FakeMarkScaleService(FakeMarkScaleService.Starter()));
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

    private sealed class StubGenerationPreferencesStore : IGenerationPreferencesStore
    {
        public Task<GenerationPreferences> Load(CancellationToken cancellationToken = default) =>
            Task.FromResult(GenerationPreferences.Empty);

        public Task Save(GenerationPreferences preferences, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<GenerationPreferences> Update(
            Func<GenerationPreferences, GenerationPreferences> update,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(update(GenerationPreferences.Empty).Normalized());
    }

    private sealed class StubUiPreferencesStore : IUiPreferencesStore
    {
        public Task<UiPreferences> Load(CancellationToken cancellationToken = default) =>
            Task.FromResult(UiPreferences.Empty);

        public Task Save(UiPreferences preferences, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<UiPreferences> Update(
            Func<UiPreferences, UiPreferences> update,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(update(UiPreferences.Empty));
    }
}
