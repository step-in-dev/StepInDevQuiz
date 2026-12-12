using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class AttemptsPanelTestHost : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    public AttemptsPanelTestHost(
        FakeQuizService? quizzes = null,
        FakeQuizAttemptService? attempts = null,
        FakeQuizAnalyticsService? analytics = null,
        FakeQuizImageService? images = null,
        FakeQuizRunService? runs = null)
    {
        Quizzes = quizzes ?? new FakeQuizService();
        Attempts = attempts ?? new FakeQuizAttemptService();
        Analytics = analytics;
        Runs = runs ?? new FakeQuizRunService();
        Runs.AttemptService = Attempts;
        Images = images ?? new FakeQuizImageService();
        Notifier = new RecordingUserNotifier();

        var services = new ServiceCollection()
            .AddScoped<IQuizService>(_ => Quizzes)
            .AddScoped<IQuizAttemptService>(_ => Attempts)
            .AddScoped<IQuizRunService>(_ => Runs)
            .AddScoped<IQuizImageService>(_ => Images)
            .AddScoped<IQuizFolderService>(_ => new FakeQuizFolderService())
            .AddScoped<ICrosswordService>(_ => new FakeCrosswordService())
            .AddScoped<ICrosswordFolderService>(_ => new FakeCrosswordFolderService())
            .AddScoped<ICrosswordPackageService>(_ => new FakeCrosswordPackageService())
            .AddScoped<IGenerationPreferencesStore>(_ => new FakeGenerationPreferencesStore())
            .AddSingleton<IUiPreferencesStore>(_ => new FakeUiPreferencesStore())
            .AddSingleton<IMarkScaleService>(_ => new FakeMarkScaleService(FakeMarkScaleService.Starter()));
        if (Analytics is not null)
        {
            services.AddScoped<IQuizAnalyticsService>(_ => Analytics);
        }

        _provider = services.BuildServiceProvider();
        Shell = new MainViewModel();
        Shell.MarkScales = [FakeMarkScaleService.Starter()];
        Shell.Notifier = Notifier;
        Shell.AttachServicesForTests(_provider);
        Workspace = new QuizWorkspaceViewModel(Shell);
    }

    public FakeQuizService Quizzes { get; }

    public FakeQuizAttemptService Attempts { get; }

    public FakeQuizAnalyticsService? Analytics { get; }

    public FakeQuizRunService Runs { get; }

    public FakeQuizImageService Images { get; }

    public RecordingUserNotifier Notifier { get; }

    public MainViewModel Shell { get; }

    public QuizWorkspaceViewModel Workspace { get; }

    public QuizAttemptsPanelViewModel Panel => Workspace.AttemptsPanel;

    public QuizEditorViewModel Attach(QuizContent quiz)
    {
        Quizzes.Seed(quiz);
        var editor = new QuizEditorViewModel(Shell, Workspace, quiz);
        Workspace.AttachEditorForTests(editor);
        return editor;
    }

    public static QuizAttemptSummary Summary(
        string fullName = "Alice",
        QuizAttemptStatus status = QuizAttemptStatus.Opened,
        int? correct = null,
        int? total = null,
        DateTimeOffset? submittedAt = null) =>
        new(
            Guid.NewGuid(),
            fullName,
            status,
            QuizContentFixtures.CreatedAt,
            submittedAt,
            correct,
            total);

    public static QuizAttemptRowViewModel CreateRow(string fullName) =>
        new(Summary(fullName));

    public static QuizAttemptRowViewModel CreateSubmittedRow(int correct, int total) =>
        new(Summary(
            status: QuizAttemptStatus.Submitted,
            correct: correct,
            total: total,
            submittedAt: QuizContentFixtures.CreatedAt.AddMinutes(5)));

    public static QuizAttemptSummary ScoredOpened(string fullName) =>
        Summary(fullName, correct: 0, total: 1) with
        {
            ProgressUpdatedAt = QuizContentFixtures.CreatedAt.AddMinutes(1)
        };

    public static void SilenceAnswersWindow(QuizAttemptsPanelViewModel panel)
    {
        panel.ShowAnswers = _ => { };
        panel.ActivateAnswers = () => { };
        panel.CloseAnswers = () => { };
    }

    public static void SeedOpenedDetail(
        FakeQuizAttemptService attempts,
        Guid attemptId,
        string answerText = "Paris")
    {
        var (answersJson, gradeJson, snapshotJson) = CreateDetailJson(Guid.NewGuid(), answerText);
        attempts.SeedDetail(
            attemptId,
            new QuizAttemptDetail(attemptId, answersJson, gradeJson, snapshotJson));
    }

    public static (string AnswersJson, string GradeJson, string SnapshotJson) CreateDetailJson(
        Guid questionId,
        string answerText = "Paris",
        bool isCorrect = true)
    {
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Capital?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, answerText)]);
        var grade = new QuizGrade(isCorrect ? 1 : 0, 1, [new QuestionGrade(questionId, isCorrect)]);
        return (
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));
    }

    public static async Task WaitForAsync(Func<bool> condition, int timeoutMs = 2000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail("Timed out waiting for attempts panel to update.");
    }

    public async ValueTask DisposeAsync()
    {
        Panel.Dispose();
        await _provider.DisposeAsync();
    }
}
