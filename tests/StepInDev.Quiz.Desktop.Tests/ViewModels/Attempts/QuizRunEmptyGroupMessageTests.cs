using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

/// <summary>
/// Regression tests for the empty-group <c>EmptyMessage</c> on 0 → 0 attempt
/// transitions, where no row diff ever fires to refresh the text.
/// </summary>
[TestFixture]
public sealed class QuizRunEmptyGroupMessageTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task CreateFirstNamedGroup_EmptyMessageNamesIt()
    {
        await using var fx = await CreateEmptyPanelAsync(initialRunName: null);
        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.RunsController.RunCount == 0);
        var run = Run(fx.Quiz.Id, "5 «А»", active: true, attempts: 0);
        fx.Host.Runs.Seed(fx.Quiz.Id, new QuizRunsOverview([run], T0));
        fx.Host.Runs.StartNewResult = run;

        await fx.Host.Panel.StartNewRunCommand.ExecuteAsync("5 «А»");

        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.EmptyMessage.Contains("«5 «А»»"));
        Assert.That(fx.Host.Panel.RunsController.SelectedRunId, Is.EqualTo(run.Id));
        Assert.That(fx.Host.Panel.EmptyMessage,
            Is.EqualTo("В группе «5 «А»» пока нет попыток. Новые попытки учеников появятся здесь."));
    }

    [Test]
    public async Task RenameEmptyActiveGroup_EmptyMessageUsesNewName()
    {
        await using var fx = await CreateEmptyPanelAsync(initialRunName: "5 «А»");
        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.RunsController.RunCount == 1
            && fx.Host.Panel.EmptyMessage.Contains("«5 «А»»"));
        var renamed = fx.InitialRun! with { Name = "5 «Б»" };
        fx.Host.Runs.Seed(fx.Quiz.Id, new QuizRunsOverview([renamed], T0));
        fx.Host.Panel.PromptRunNameAsync = (_, _, _, _, _, _) =>
            Task.FromResult<string?>("5 «Б»");

        await fx.Host.Panel.RenameRunCommand.ExecuteAsync(null);

        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.EmptyMessage.Contains("«5 «Б»»"));
    }

    private static QuizRunSummary Run(Guid quizId, string name, bool active, int attempts) =>
        new(Guid.NewGuid(), quizId, name, T0, active, attempts, 0, T0);

    private sealed class EmptyPanelFixture(
        AttemptsPanelTestHost host,
        QuizContent quiz,
        QuizRunSummary? initialRun) : IAsyncDisposable
    {
        public AttemptsPanelTestHost Host { get; } = host;

        public QuizContent Quiz { get; } = quiz;

        public QuizRunSummary? InitialRun { get; } = initialRun;

        public async ValueTask DisposeAsync() => await Host.DisposeAsync();
    }

    private static async Task<EmptyPanelFixture> CreateEmptyPanelAsync(string? initialRunName)
    {
        var quiz = QuizContentFixtures.EmptyQuiz("EmptyGroupQuiz");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);
        var initialRun = initialRunName is null
            ? null
            : Run(quiz.Id, initialRunName, active: true, attempts: 0);
        QuizRunsOverview overview = initialRun is null
            ? new QuizRunsOverview([], null)
            : new QuizRunsOverview([initialRun], T0);
        host.Runs.Seed(quiz.Id, overview);

        host.Attach(quiz);
        return new EmptyPanelFixture(host, quiz, initialRun);
    }
}
