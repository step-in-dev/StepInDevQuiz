using System.Globalization;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Hosting;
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
        Assert.That(controller.LabelFor(controller.SelectedRunId), Is.EqualTo("5 «Б»"));
        Assert.That(controller.AllChipText, Is.EqualTo("Все (5)"));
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
        Assert.That(controller.AllChipText, Is.EqualTo("Все (3)"));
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
    public void AllChipText_CountsTotalAttempts_AndSelectedChipShowsOwnCount()
    {
        var quizId = Guid.NewGuid();
        var first = Run(quizId, "5 «А»", active: false, attempts: 2);
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));

        Assert.That(controller.AllChipText, Is.EqualTo("Все (5)"));
        var selectedChip = controller.VisibleChips.Single(chip => chip.IsSelected);
        Assert.That(selectedChip.ChipText, Is.EqualTo("5 «Б» (3)"));

        controller.Select(null);
        Assert.That(controller.AllChipText, Is.EqualTo("Все (5)"));
        Assert.That(controller.VisibleChips.Any(chip => chip.IsSelected), Is.False);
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
        Assert.That(controller.ShowClearAllAttempts, Is.False);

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
        Assert.That(fx.Host.Panel.RunsController.VisibleChips.Select(chip => chip.RunId),
            Does.Contain(fx.ActiveRun.Id).And.Contain(fx.FirstRun.Id));
        Assert.That(fx.Host.Panel.RunsController.IsAllRunsSelected, Is.False);
        Assert.That(fx.Host.Panel.RunsController.ShowAllOption, Is.True);
        Assert.That(fx.Host.Panel.RunsController.AllChipText, Is.EqualTo("Все (3)"));
    }

    [Test]
    public async Task SelectAllRuns_LoadsAllAttempts()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        fx.Host.Panel.SelectRunByIdCommand.Execute(null);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Panel.Attempts.Count == 3);
        Assert.That(fx.Host.Attempts.ListRunIdHistory[^1], Is.Null);
        Assert.That(fx.Host.Panel.RunsController.EffectiveRunId, Is.Null);
    }

    [Test]
    public async Task StartNewRun_NameFromFlyoutCallsServiceAndSelectsNewRun()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        var newRunId = Guid.NewGuid();
        var newRun = Run(fx.Quiz.Id, "5 «В»", active: true, attempts: 0) with { Id = newRunId };
        var archivedActive = fx.ActiveRun with { IsActive = false };
        fx.Host.Runs.Seed(fx.Quiz.Id, new QuizRunsOverview([fx.FirstRun, archivedActive, newRun], T0));
        fx.Host.Runs.StartNewResult = newRun;

        await fx.Host.Panel.StartNewRunCommand.ExecuteAsync("  5 «В»  ");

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
    public async Task MoveAttemptsToRun_CallsServiceWithRowAndTargetRun()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();

        await fx.Host.Panel.MoveAttemptsToRunAsync([fx.BobId], fx.FirstRun.Id);

        Assert.That(fx.Host.Runs.MoveBatchCalls, Has.Count.EqualTo(1));
        Assert.That(fx.Host.Runs.MoveBatchCalls[0].AttemptIds, Is.EqualTo(new[] { fx.BobId }));
        Assert.That(fx.Host.Runs.MoveBatchCalls[0].TargetRunId, Is.EqualTo(fx.FirstRun.Id));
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

    [Test]
    public void Select_UnknownRun_DerivedTextDoesNotThrow()
    {
        var quizId = Guid.NewGuid();
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizId, new QuizRunsOverview([active], T0));

        // StartNewRun/Split select the created run before the next overview arrives.
        controller.Select(Guid.NewGuid());

        Assert.DoesNotThrow(() => _ = controller.AllChipText);
        Assert.DoesNotThrow(() => _ = controller.ArchivedBannerText);
        Assert.That(controller.LabelFor(controller.SelectedRunId), Is.EqualTo("Группа"));
        Assert.That(controller.HasSelectedRun, Is.False);
    }

    [Test]
    public void Reset_ClearsRunsAndNextOverviewResetsToActive()
    {
        var quizId = Guid.NewGuid();
        var first = Run(quizId, "5 «А»", active: false, attempts: 2);
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var overview = new QuizRunsOverview([first, active], T0);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizId, overview);
        controller.Select(first.Id);

        controller.Reset();

        Assert.That(controller.RunCount, Is.EqualTo(0));
        Assert.That(controller.Summaries, Is.Empty);
        Assert.That(controller.SelectedRunId, Is.Null);
        Assert.That(controller.IsAllRunsSelected, Is.False);

        controller.ApplyOverview(quizId, overview);

        Assert.That(controller.SelectedRunId, Is.EqualTo(active.Id));
    }

    [Test]
    public void Strip_NoRuns_NoChipsNoOverflow()
    {
        var controller = new QuizRunsController();

        Assert.That(controller.VisibleChips, Is.Empty);
        Assert.That(controller.OverflowItems, Is.Empty);
        Assert.That(controller.HasOverflowRuns, Is.False);
        Assert.That(controller.AllChipText, Is.EqualTo("Все (0)"));
    }

    [Test]
    public void ApplyOverview_UnchangedPoll_DoesNotNotifyStripDerived()
    {
        var quizId = Guid.NewGuid();
        var first = Run(quizId, "5 «А»", active: false, attempts: 2);
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));
        var notified = new List<string?>();
        controller.PropertyChanged += (_, args) => notified.Add(args.PropertyName);

        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));

        Assert.That(notified, Does.Not.Contain(nameof(QuizRunsController.HasOverflowRuns)));
        Assert.That(notified, Does.Not.Contain(nameof(QuizRunsController.OverflowButtonText)));
        Assert.That(notified, Does.Not.Contain(nameof(QuizRunsController.ArchivedBannerText)));

        var changed = active with { AttemptCount = 4 };
        notified.Clear();
        controller.ApplyOverview(quizId, new QuizRunsOverview([first, changed], T0));

        Assert.That(notified.Count(name => name == nameof(QuizRunsController.HasOverflowRuns)), Is.EqualTo(1));
        Assert.That(notified.Count(name => name == nameof(QuizRunsController.OverflowButtonText)), Is.EqualTo(1));
        Assert.That(controller.AllChipText, Is.EqualTo("Все (6)"));
    }

    [Test]
    public void SelectionChanged_FiresOncePerSelectionTransition()
    {
        var quizId = Guid.NewGuid();
        var first = Run(quizId, "5 «А»", active: false, attempts: 2);
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));
        var fires = 0;
        controller.SelectionChanged += (_, _) => fires++;

        controller.Select(null);
        Assert.That(fires, Is.EqualTo(1));

        controller.Select(null);
        Assert.That(fires, Is.EqualTo(1), "Re-selecting «Все» is not a transition.");

        controller.Select(active.Id);
        Assert.That(fires, Is.EqualTo(2));

        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));
        Assert.That(fires, Is.EqualTo(2), "Unchanged poll must not re-fire.");

        controller.Select(first.Id);
        Assert.That(fires, Is.EqualTo(3));

        controller.ApplyOverview(quizId, new QuizRunsOverview([active], T0));
        Assert.That(fires, Is.EqualTo(4), "Fallback after the selected run vanished fires once.");
        Assert.That(controller.SelectedRunId, Is.EqualTo(active.Id));
    }

    [Test]
    public async Task ApplyRowRunActions_TiedOpenedAtUnsortedRows_ExactSplitCounts()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        var runId = fx.ActiveRun.Id;
        var early = T0;
        var late = T0.AddMinutes(5);
        var ann = Row("Ann", runId, early);
        var zoe = Row("Zoe", runId, late);
        var cara = Row("Cara", runId, early);
        var bob = Row("Bob", runId, late);
        var eve = Row("Eve", fx.FirstRun.Id, early);
        fx.Host.Panel.Attempts.Clear();
        fx.Host.Panel.Attempts.Add(ann);
        fx.Host.Panel.Attempts.Add(zoe);
        fx.Host.Panel.Attempts.Add(cara);
        fx.Host.Panel.Attempts.Add(bob);
        fx.Host.Panel.Attempts.Add(eve);

        fx.Host.Panel.ApplyRowRunActions();

        var lateTime = late.ToLocalTime().ToString("HH:mm", CultureInfo.CurrentCulture);
        var lateHeader = $"Отделить 2 попытки (с {lateTime} и новее) в новую группу…";
        Assert.That(zoe.CanSplit, Is.True);
        Assert.That(zoe.SplitMenuHeader, Is.EqualTo(lateHeader));
        Assert.That(bob.CanSplit, Is.True);
        Assert.That(bob.SplitMenuHeader, Is.EqualTo(lateHeader));
        Assert.That(ann.CanSplit, Is.False);
        Assert.That(ann.SplitMenuHeader, Is.EqualTo("Отделить в новую группу…"));
        Assert.That(cara.CanSplit, Is.False);
        Assert.That(eve.CanSplit, Is.False);
    }

    [Test]
    public void ApplyOverview_RunsDropToOne_ClearsAllRunsSelection()
    {
        var quizId = Guid.NewGuid();
        var first = Run(quizId, "5 «А»", active: false, attempts: 2);
        var active = Run(quizId, "5 «Б»", active: true, attempts: 3);
        var controller = new QuizRunsController();
        controller.ApplyOverview(quizId, new QuizRunsOverview([first, active], T0));
        controller.Select(null);

        controller.ApplyOverview(quizId, new QuizRunsOverview([active], T0));

        Assert.That(controller.IsAllRunsSelected, Is.False);
        Assert.That(controller.SelectedRunId, Is.EqualTo(active.Id));
    }

    [Test]
    public async Task StartNewRun_DerivedTextReadDuringSelectionChange_DoesNotThrow()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        string? allChipTextDuringSelection = null;
        string? archivedBannerDuringSelection = null;
        fx.Host.Panel.RunsController.SelectionChanged += (_, _) =>
        {
            allChipTextDuringSelection = fx.Host.Panel.RunsController.AllChipText;
            archivedBannerDuringSelection = fx.Host.Panel.RunsController.ArchivedBannerText;
            _ = fx.Host.Panel.RunsController.LabelFor(fx.Host.Panel.RunsController.SelectedRunId);
            _ = fx.Host.Panel.RunsController.HasSelectedRun;
        };
        var newRunId = Guid.NewGuid();
        var newRun = Run(fx.Quiz.Id, "5 «В»", active: true, attempts: 0) with { Id = newRunId };
        var archivedActive = fx.ActiveRun with { IsActive = false };
        fx.Host.Runs.Seed(fx.Quiz.Id, new QuizRunsOverview([fx.FirstRun, archivedActive, newRun], T0));
        fx.Host.Runs.StartNewResult = newRun;

        await fx.Host.Panel.StartNewRunCommand.ExecuteAsync("5 «В»");

        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.RunsController.SelectedRunId == newRunId);
        Assert.That(allChipTextDuringSelection, Is.Not.Null);
        Assert.That(archivedBannerDuringSelection, Is.Not.Null);
        Assert.That(fx.Host.Notifier.Errors, Is.Empty);
    }

    [Test]
    public async Task SwitchingToPracticeQuiz_ClearsRuns_AndReturningToQuizResetsToActiveRun()
    {
        await using var fx = await CreatePanelWithTwoRunsAsync();
        fx.Host.Panel.SelectRunByIdCommand.Execute(fx.FirstRun.Id);
        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Panel.Attempts.Count == 1);

        var practiceQuiz = QuizContentFixtures.EmptyQuiz("PracticeQuiz")
            with { Code = "PRCT9B", Mode = QuizMode.Practice };
        fx.Host.Attempts.SetQuizMode(practiceQuiz.Code, QuizMode.Practice);
        fx.Host.Attach(practiceQuiz);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Panel.RunsController.RunCount == 0);

        fx.Host.Attach(fx.Quiz);

        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.RunsController.SelectedRunId == fx.ActiveRun.Id);
    }

    [Test]
    public async Task PanelSync_SetsQuizNodeLastAttemptAtFromAllRunsOverview()
    {
        var archivedLatest = T0.AddHours(2);
        await using var fx = await CreatePanelWithTwoRunsAsync(archivedLatest);
        // Panel sync reports to Shell.QuizWorkspace (same instance as the panel's
        // workspace in production; AttemptsPanelTestHost hosts a second one for the panel).
        var workspace = fx.Host.Shell.QuizWorkspace;
        await workspace.LoadAsync();
        await AttemptsPanelTestHost.WaitForAsync(() =>
            workspace.TreeRoots.OfType<QuizNodeViewModel>()
                .Any(node => node.Id == fx.Quiz.Id));

        fx.Host.Panel.RefreshNow();
        await AttemptsPanelTestHost.WaitForAsync(() =>
            workspace.TreeRoots.OfType<QuizNodeViewModel>()
                .FirstOrDefault(node => node.Id == fx.Quiz.Id)?.LastAttemptAt == archivedLatest,
            timeoutMs: 10000);
    }

    [Test]
    public async Task BuildReviewUrl_IncludesRunOnlyWhenRunIdGiven()
    {
        await using var server = new DesktopReviewServer([]);
        await server.EnsureStartedAsync();
        var quizId = Guid.NewGuid();
        var runId = Guid.NewGuid();

        var withRun = server.BuildReviewUrl(quizId, null, false, runId);
        Assert.That(withRun, Does.Contain($"&run={runId:D}"));

        var allRuns = server.BuildReviewUrl(quizId, null, false, null);
        Assert.That(allRuns, Does.Not.Contain("&run="));
    }

    [Test]
    public async Task NotifyRevision_RunChange_ReloadsReportEvenWithSameCounts()
    {
        var quizId = Guid.NewGuid();
        var firstRunId = Guid.NewGuid();
        var secondRunId = Guid.NewGuid();
        var calls = new List<Guid?>();
        var view = new QuizErrorAnalysisViewModel(
            _ => { },
            (reportQuizId, runId, _) =>
            {
                calls.Add(runId);
                return Task.FromResult(new QuizAnalyticsReport(reportQuizId, "Тест", 1, T0, []));
            });
        view.SetVisible(true);

        view.NotifyRevision(quizId, 1, T0, firstRunId);
        await AttemptsPanelTestHost.WaitForAsync(() => calls.Count == 1);

        view.NotifyRevision(quizId, 1, T0, secondRunId);
        await AttemptsPanelTestHost.WaitForAsync(() => calls.Count == 2);

        Assert.That(calls, Is.EqualTo(new Guid?[] { firstRunId, secondRunId }));
    }

    private static QuizRunSummary Run(Guid quizId, string name, bool active, int attempts) =>
        new(Guid.NewGuid(), quizId, name, T0, active, attempts, 0, T0);

    private static QuizAttemptRowViewModel Row(string fullName, Guid runId, DateTimeOffset openedAt) =>
        new(new QuizAttemptSummary(
            Guid.NewGuid(),
            fullName,
            Domain.Attempts.QuizAttemptStatus.Opened,
            openedAt,
            SubmittedAt: null,
            Correct: null,
            Total: null,
            null,
            null,
            null,
            null,
            null,
            runId));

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

    private static async Task<PanelFixture> CreatePanelWithTwoRunsAsync(
        DateTimeOffset? archivedLatestActivityAt = null)
    {
        var quiz = QuizContentFixtures.EmptyQuiz("RunsQuiz");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);
        var firstRun = Run(quiz.Id, "5 «А»", active: false, attempts: 1);
        if (archivedLatestActivityAt is { } archivedLatest)
        {
            firstRun = firstRun with { LatestActivityAt = archivedLatest };
        }

        var activeRun = Run(quiz.Id, "5 «Б»", active: true, attempts: 2);
        var lastAttemptAt = archivedLatestActivityAt ?? T0;
        host.Runs.Seed(quiz.Id, new QuizRunsOverview([firstRun, activeRun], lastAttemptAt));

        var ann = FakeQuizAttemptService.Summary("Ann", T0, firstRun.Id);
        var zoe = FakeQuizAttemptService.Summary("Zoe", T0.AddMinutes(1), activeRun.Id);
        var bob = FakeQuizAttemptService.Summary("Bob", T0.AddMinutes(2), activeRun.Id);
        attempts.Seed(quiz.Id, ann, zoe, bob);

        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => host.Panel.Attempts.Count == 2);
        return new PanelFixture(host, quiz, firstRun, activeRun, bob.Id);
    }
}
