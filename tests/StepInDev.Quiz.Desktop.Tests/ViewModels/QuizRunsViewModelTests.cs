using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizRunsViewModelTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    // --- QuizRunsController unit tests ---

    [Test]
    public void ApplyOverview_SelectsActiveRunByDefault()
    {
        var quizId = Guid.NewGuid();
        var first = Run(quizId, "5 «А»", active: false, attempts: 2);
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = new QuizRunsController();

        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));

        Assert.That(controller.SelectedRunId, Is.EqualTo(active.Id));
        Assert.That(controller.EffectiveRunId, Is.EqualTo(active.Id));
        Assert.That(controller.HasSelectedRun, Is.True);
        Assert.That(controller.SelectedLabel, Is.EqualTo("5 «Б»"));
    }

    [Test]
    public void ApplyOverview_PreservesSpecificSelectionAcrossPolls()
    {
        var quizId = Guid.NewGuid();
        var first = Run(quizId, "5 «А»", active: false, attempts: 2);
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));
        controller.Select(first.Id);

        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));

        Assert.That(controller.SelectedRunId, Is.EqualTo(first.Id));
        Assert.That(controller.EffectiveRunId, Is.EqualTo(first.Id));
    }

    [Test]
    public void SelectNull_SelectsAllRuns()
    {
        var quizId = Guid.NewGuid();
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizId, new QuizRunsOverview([active], T0));

        controller.Select(null);

        Assert.That(controller.IsAllRunsSelected, Is.True);
        Assert.That(controller.EffectiveRunId, Is.Null);
        Assert.That(controller.HasSelectedRun, Is.False);
        Assert.That(controller.SelectedLabel, Is.EqualTo("Все проведения"));
    }

    [Test]
    public void ApplyOverview_SelectedRunDeleted_FallsBackToActive()
    {
        var quizId = Guid.NewGuid();
        var first = Run(quizId, "5 «А»", active: false, attempts: 2);
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));
        controller.Select(first.Id);

        controller.ApplyOverview(quizId, new QuizRunsOverview([active], T0));

        Assert.That(controller.SelectedRunId, Is.EqualTo(active.Id));
    }

    [Test]
    public void ApplyOverview_QuizChanged_ResetsToNewQuizActiveRun()
    {
        var quizA = Guid.NewGuid();
        var quizB = Guid.NewGuid();
        var runA = Run(quizA, "5 «А»", active: false, attempts: 1);
        var runB = Run(quizB, "6 «А»", active: true, attempts: 4);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizA, new QuizRunsOverview([runA, Run(quizA, "x", true, 1)], T0));
        controller.Select(runA.Id);

        controller.ApplyOverview(quizB, new QuizRunsOverview([runB], T0));

        Assert.That(controller.SelectedRunId, Is.EqualTo(runB.Id));
    }

    [Test]
    public void SelectedBadgeText_CountsSelectedRunAttempts_OrTotalForAllRuns()
    {
        var quizId = Guid.NewGuid();
        var first = Run(quizId, "5 «А»", active: false, attempts: 2);
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));

        Assert.That(controller.SelectedBadgeText, Does.Contain("(3)"));

        controller.Select(null);
        Assert.That(controller.SelectedBadgeText, Does.Contain("(5)"));
    }

    [Test]
    public void ClearAttemptsHeader_AllRunsWithTwoPlusRuns_SaysAllResults()
    {
        var quizId = Guid.NewGuid();
        var first = Run(quizId, "5 «А»", active: false, attempts: 2);
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));

        Assert.That(controller.ClearAttemptsHeader, Is.EqualTo("Очистить результаты…"));

        controller.Select(null);
        Assert.That(controller.ClearAttemptsHeader, Is.EqualTo("Очистить все результаты…"));
        Assert.That(controller.ShowClearAllAttempts, Is.True);
    }

    [Test]
    public void FormatLabel_UnnamedRun_FormatsCreatedAtWithYearForPastYear()
    {
        var run = Run(Guid.NewGuid(), string.Empty, active: true, attempts: 1)
            with { CreatedAt = new DateTimeOffset(2024, 3, 5, 9, 30, 0, TimeSpan.Zero) };

        var label = QuizRunsController.FormatLabel(run);

        Assert.That(label, Does.Contain("2024"));
        Assert.That(label, Does.Match(@"\d{1,2}:\d{2}"));
    }

    // --- Panel integration tests ---

    [Test]
    public async Task Attach_LoadsOnlyActiveRunAttemptsAndPassesRunIdToService()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();

        Assert.That(fx.Host.Panel.Attempts.Select(row => row.FullName),
            Does.Contain("Zoe").And.Contain("Bob").And.Not.Contain("Ann"));
        Assert.That(fx.Host.Attempts.ListRunIdHistory, Does.Contain((Guid?)fx.ActiveRun.Id));
        Assert.That(fx.Host.Panel.RunsController.SelectedRunId, Is.EqualTo(fx.ActiveRun.Id));
        Assert.That(fx.Host.Panel.RunsController.PickerItems,
            Has.Some.Matches<QuizRunMenuItemViewModel>(item =>
                item.IsAllRunsChoice && item.RunId is null));
    }

    [Test]
    public async Task SelectAllRuns_LoadsAllAttempts()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        var allRunsItem = fx.Host.Panel.RunsController.PickerItems.Single(item => item.IsAllRunsChoice);

        fx.Host.Panel.SelectRunCommand.Execute(allRunsItem);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Panel.Attempts.Count == 3);
        Assert.That(fx.Host.Attempts.ListRunIdHistory[^1], Is.Null);
        Assert.That(fx.Host.Panel.RunsController.EffectiveRunId, Is.Null);
    }

    [Test]
    public async Task StartNewRun_PromptsNameCallsServiceAndSelectsNewRun()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        var newRunId = Guid.NewGuid();
        var newRun = Run(fx.Quiz.Id, "5 «В»", active: true, attempts: 0) with { Id = newRunId };
        var archivedActive = fx.ActiveRun with { IsActive = false };
        fx.Host.Runs.Seed(fx.Quiz.Id, new QuizRunsOverview([fx.FirstRun, archivedActive, newRun], T0));
        fx.Host.Runs.StartNewResult = newRun;
        fx.Host.Panel.PromptRunNameAsync = (_, _, _, _, _, _) => Task.FromResult<string?>("  5 «В»  ");

        await fx.Host.Panel.StartNewRunCommand.ExecuteAsync(null);

        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.RunsController.SelectedRunId == newRunId);
        Assert.That(fx.Host.Runs.StartNewCalls,
            Has.Some.EqualTo((fx.Quiz.Id, (string?)"5 «В»")));
    }

    [Test]
    public async Task RenameRun_CallsServiceWithTrimmedName()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        fx.Host.Panel.PromptRunNameAsync = (_, _, _, _, _, _) => Task.FromResult<string?>("  5 «Б» (2 гр.)  ");

        await fx.Host.Panel.RenameRunCommand.ExecuteAsync(null);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Runs.RenameCalls.Count == 1);
        Assert.That(fx.Host.Runs.RenameCalls[0].RunId, Is.EqualTo(fx.ActiveRun.Id));
        Assert.That(fx.Host.Runs.RenameCalls[0].Name, Is.EqualTo("5 «Б» (2 гр.)"));
    }

    [Test]
    public async Task DeleteRun_Confirmed_CallsService()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        fx.Host.Panel.ConfirmAsync = (_, _) => Task.FromResult(true);

        await fx.Host.Panel.DeleteRunCommand.ExecuteAsync(null);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Runs.DeleteCalls.Count == 1);
        Assert.That(fx.Host.Runs.DeleteCalls[0], Is.EqualTo(fx.ActiveRun.Id));
    }

    [Test]
    public async Task MoveAttempt_CallsServiceWithRowAndTargetRun()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();

        await fx.Host.Panel.MoveAttemptCommand.ExecuteAsync(new MoveAttemptToRunRequest(fx.BobId, fx.FirstRun.Id));

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Runs.MoveCalls.Count == 1);
        Assert.That(fx.Host.Runs.MoveCalls[0].AttemptId, Is.EqualTo(fx.BobId));
        Assert.That(fx.Host.Runs.MoveCalls[0].TargetRunId, Is.EqualTo(fx.FirstRun.Id));
    }

    [Test]
    public async Task SplitAttempt_PromptsAndCallsService()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        fx.Host.Panel.PromptRunNameAsync = (_, _, _, _, _, _) => Task.FromResult<string?>("Поздние");
        var row = fx.Host.Panel.Attempts.Single(item => item.Id == fx.BobId);

        await fx.Host.Panel.SplitAttemptCommand.ExecuteAsync(row);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Runs.SplitCalls.Count == 1);
        Assert.That(fx.Host.Runs.SplitCalls[0].PivotAttemptId, Is.EqualTo(fx.BobId));
        Assert.That(fx.Host.Runs.SplitCalls[0].Name, Is.EqualTo("Поздние"));
    }

    [Test]
    public async Task SplitAttempt_CancelledPrompt_DoesNotCallService()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        fx.Host.Panel.PromptRunNameAsync = (_, _, _, _, _, _) => Task.FromResult<string?>(null);
        var row = fx.Host.Panel.Attempts.Single(item => item.Id == fx.BobId);

        await fx.Host.Panel.SplitAttemptCommand.ExecuteAsync(row);

        Assert.That(fx.Host.Runs.SplitCalls, Is.Empty);
    }

    private static QuizRunSummary Run(Guid quizId, string name, bool active, int attempts) =>
        new(Guid.NewGuid(), quizId, name, T0, active, attempts, 0, T0);

    private sealed class PanelFixture(
        AttemptsPanelTestHost host,
        QuizContent quiz,
        QuizRunSummary firstRun,
        QuizRunSummary activeRun,
        Guid bobId) : IAsyncDisposable
    {
        public AttemptsPanelTestHost Host { get; } = host;

        public QuizContent Quiz { get; } = quiz;

        public QuizRunSummary FirstRun { get; } = firstRun;

        public QuizRunSummary ActiveRun { get; } = activeRun;

        public Guid BobId { get; } = bobId;

        public async ValueTask DisposeAsync() => await Host.DisposeAsync();
    }

    private static async Task<PanelFixture> CreatePanelWithTwoRunsAsync()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("RunsQuiz");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);
        var firstRun = Run(quiz.Id, "5 «А»", active: false, attempts: 1);
        var activeRun = Run(quiz.Id, "5 «Б»", active: true, attempts: 2);
        host.Runs.Seed(quiz.Id, new QuizRunsOverview([firstRun, activeRun], T0));

        var ann = FakeQuizAttemptService.Summary("Ann", T0, firstRun.Id);
        var zoe = FakeQuizAttemptService.Summary("Zoe", T0.AddMinutes(1), activeRun.Id);
        var bob = FakeQuizAttemptService.Summary("Bob", T0.AddMinutes(2), activeRun.Id);
        attempts.Seed(quiz.Id, ann, zoe, bob);

        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => host.Panel.Attempts.Count == 2);
        return new PanelFixture(host, quiz, firstRun, activeRun, bob.Id);
    }
}
