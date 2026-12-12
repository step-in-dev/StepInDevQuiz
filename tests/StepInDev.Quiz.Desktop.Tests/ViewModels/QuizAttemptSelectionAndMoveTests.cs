using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptSelectionAndMoveTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    // --- QuizAttemptSelectionController (pure) ---

    [Test]
    public void ToggleRow_SelectsDeselectsAndUpdatesTriState()
    {
        var runs = Runs();
        var rows = Rows(runs);
        var selection = new QuizAttemptSelectionController();

        selection.ToggleRow(rows[0], rows, runs, isShiftHeld: false);

        Assert.That(rows[0].IsSelected, Is.True);
        Assert.That(selection.SelectedCount, Is.EqualTo(1));
        Assert.That(selection.HasSelection, Is.True);
        Assert.That(selection.SelectionSummaryText, Is.EqualTo("Выбрано: 1"));
        Assert.That(selection.SelectAllState, Is.Null);

        selection.ToggleRow(rows[0], rows, runs, isShiftHeld: false);

        Assert.That(rows[0].IsSelected, Is.False);
        Assert.That(selection.SelectedCount, Is.EqualTo(0));
        Assert.That(selection.SelectAllState, Is.False);
    }

    [Test]
    public void ToggleRow_ShiftClick_SelectsRangeForwardAndBackward()
    {
        var runs = Runs();
        var rows = Rows(runs);
        var selection = new QuizAttemptSelectionController();
        selection.ToggleRow(rows[0], rows, runs, isShiftHeld: false);

        selection.ToggleRow(rows[2], rows, runs, isShiftHeld: true);

        Assert.That(rows.All(row => row.IsSelected), Is.True);
        Assert.That(selection.SelectAllState, Is.True);

        var backward = Rows(runs);
        var selection2 = new QuizAttemptSelectionController();
        selection2.ToggleRow(backward[2], backward, runs, isShiftHeld: false);
        selection2.ToggleRow(backward[0], backward, runs, isShiftHeld: true);

        Assert.That(backward.All(row => row.IsSelected), Is.True);
        Assert.That(selection2.GetSelectedIds(backward), Has.Count.EqualTo(3));
    }

    [Test]
    public void ToggleAll_SelectsEveryRowThenClears()
    {
        var runs = Runs();
        var rows = Rows(runs);
        var selection = new QuizAttemptSelectionController();

        selection.ToggleAll(rows, runs);

        Assert.That(selection.SelectAllState, Is.True);
        Assert.That(selection.SelectedCount, Is.EqualTo(3));

        selection.ToggleAll(rows, runs);

        Assert.That(selection.SelectAllState, Is.False);
        Assert.That(selection.SelectedCount, Is.EqualTo(0));
        Assert.That(rows.Any(row => row.IsSelected), Is.False);
    }

    [Test]
    public void Reconcile_KeepsSelectionWhenRowInstanceIsReplacedAndPrunesMissing()
    {
        var runs = Runs();
        var rows = Rows(runs);
        var selection = new QuizAttemptSelectionController();
        selection.ToggleRow(rows[1], rows, runs, isShiftHeld: false);
        var replacement = Row(rows[1].Id, rows[1].FullName, runs[0].Id, submitted: true);
        var next = new List<QuizAttemptRowViewModel> { rows[0], replacement, rows[2] };

        selection.Reconcile(next, runs);

        Assert.That(replacement.IsSelected, Is.True);
        Assert.That(selection.SelectedCount, Is.EqualTo(1));

        selection.Reconcile([rows[0], rows[2]], runs);

        Assert.That(selection.SelectedCount, Is.EqualTo(0));
        Assert.That(selection.HasSelection, Is.False);
    }

    [Test]
    public void BuildMoveTargetsFor_ExcludesRunOnlyWhenAllTargetsAlreadyInside()
    {
        var runs = Runs();
        var rowA = Row(Guid.NewGuid(), "Ann", runs[0].Id);
        var rowA2 = Row(Guid.NewGuid(), "Bob", runs[0].Id);
        var rowB = Row(Guid.NewGuid(), "Cara", runs[1].Id);

        var singleRunTargets = QuizAttemptSelectionController.BuildMoveTargetsFor([rowA, rowA2], runs);
        Assert.That(singleRunTargets.Select(target => target.RunId),
            Is.EqualTo(new[] { runs[1].Id }));
        Assert.That(singleRunTargets[0].Label, Is.EqualTo("5 «Б»"));
        Assert.That(singleRunTargets[0].MenuHeader, Does.Contain("• текущая"));

        var mixedTargets = QuizAttemptSelectionController.BuildMoveTargetsFor([rowA, rowB], runs);
        Assert.That(mixedTargets.Select(target => target.RunId),
            Is.EquivalentTo(new[] { runs[0].Id, runs[1].Id }));

        Assert.That(QuizAttemptSelectionController.BuildMoveTargetsFor([], runs), Is.Empty);
    }

    [Test]
    public void MoveTargetItems_FollowSelectionAndClearWithIt()
    {
        var runs = Runs();
        var rows = Rows(runs);
        var selection = new QuizAttemptSelectionController();

        selection.ToggleRow(rows[0], rows, runs, isShiftHeld: false);

        Assert.That(selection.HasMoveTargets, Is.True);
        Assert.That(selection.MoveTargetItems.Select(target => target.RunId),
            Is.EqualTo(new[] { runs[1].Id }));

        selection.Clear(rows);

        Assert.That(selection.HasMoveTargets, Is.False);
        Assert.That(selection.MoveTargetItems, Is.Empty);
    }

    [Test]
    public void SelectionController_InitialSelectAllState_IsFalse()
    {
        Assert.That(new QuizAttemptSelectionController().SelectAllState, Is.False);
    }

    [Test]
    public void Forget_ClearsAnchorSoShiftClickDoesNotRangeFromMovedRow()
    {
        var runs = Runs();
        var rows = Rows(runs);
        var selection = new QuizAttemptSelectionController();
        selection.ToggleRow(rows[0], rows, runs, isShiftHeld: false);
        selection.ToggleRow(rows[1], rows, runs, isShiftHeld: false);

        selection.Forget([rows[1].Id], rows, runs);
        selection.ToggleRow(rows[2], rows, runs, isShiftHeld: true);

        Assert.That(rows[0].IsSelected, Is.True);
        Assert.That(rows[1].IsSelected, Is.False);
        Assert.That(rows[2].IsSelected, Is.True);
        Assert.That(selection.SelectedCount, Is.EqualTo(2));
    }

    // --- Panel integration ---

    [Test]
    public async Task ResolveActionRows_SelectedPivotInMultiSelection_ReturnsWholeSelection()
    {
        await using var fx = await CreatePanelAsync();
        var rows = fx.Host.Panel.Attempts.ToList();
        fx.Host.Panel.ToggleRowSelection(rows[0], isShiftHeld: false);
        fx.Host.Panel.ToggleRowSelection(rows[1], isShiftHeld: false);

        Assert.That(fx.Host.Panel.ResolveActionRows(rows[0]),
            Is.EquivalentTo(new[] { rows[0], rows[1] }));
        Assert.That(fx.Host.Panel.ResolveActionRows(rows[2]),
            Is.EqualTo(new[] { rows[2] }));
        Assert.That(fx.Host.Panel.ResolveActionRows(null),
            Is.EquivalentTo(new[] { rows[0], rows[1] }));
    }

    [Test]
    public async Task MoveSelectedToRun_CallsBatchServiceAndClearsSelection()
    {
        await using var fx = await CreatePanelAsync();
        var rows = fx.Host.Panel.Attempts.ToList();
        fx.Host.Panel.ToggleRowSelection(rows[0], isShiftHeld: false);
        fx.Host.Panel.ToggleRowSelection(rows[1], isShiftHeld: false);
        Assert.That(fx.Host.Panel.ShowSelectionBar, Is.True);

        await fx.Host.Panel.MoveSelectedToRunCommand.ExecuteAsync(fx.FirstRun.Id);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Runs.MoveBatchCalls.Count == 1);
        Assert.That(fx.Host.Runs.MoveBatchCalls[0].TargetRunId, Is.EqualTo(fx.FirstRun.Id));
        Assert.That(fx.Host.Runs.MoveBatchCalls[0].AttemptIds,
            Is.EquivalentTo(new[] { rows[0].Id, rows[1].Id }));
        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Panel.Selection.SelectedCount == 0);
    }

    [Test]
    public async Task MoveSelectedToNewRun_CallsServiceAndSelectsNewRun()
    {
        await using var fx = await CreatePanelAsync();
        var newRunId = Guid.NewGuid();
        var newRun = Run(fx.Quiz.Id, "Поздние", active: false, attempts: 2, id: newRunId);
        fx.Host.Runs.MoveToNewRunResult = new QuizRunSplitResult(newRun, 2);
        fx.Host.Runs.Seed(fx.Quiz.Id, new QuizRunsOverview(
            [fx.FirstRun, fx.ActiveRun, newRun], T0));
        var rows = fx.Host.Panel.Attempts.ToList();
        fx.Host.Panel.ToggleRowSelection(rows[0], isShiftHeld: false);
        fx.Host.Panel.ToggleRowSelection(rows[1], isShiftHeld: false);

        await fx.Host.Panel.MoveSelectedToNewRunCommand.ExecuteAsync("Поздние");

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Runs.MoveToNewRunCalls.Count == 1);
        Assert.That(fx.Host.Runs.MoveToNewRunCalls[0].Name, Is.EqualTo("Поздние"));
        Assert.That(fx.Host.Runs.MoveToNewRunCalls[0].AttemptIds,
            Is.EquivalentTo(new[] { rows[0].Id, rows[1].Id }));
        await AttemptsPanelTestHost.WaitForAsync(() =>
            fx.Host.Panel.RunsController.SelectedRunId == newRunId);
    }

    [Test]
    public async Task DeleteSelectedAttempts_Confirmed_DeletesBatchAndClearsSelection()
    {
        await using var fx = await CreatePanelAsync();
        fx.Host.Panel.ConfirmAsync = (_, _) => Task.FromResult(true);
        var rows = fx.Host.Panel.Attempts.ToList();
        fx.Host.Panel.ToggleRowSelection(rows[0], isShiftHeld: false);
        fx.Host.Panel.ToggleRowSelection(rows[2], isShiftHeld: false);

        await fx.Host.Panel.DeleteSelectedAttemptsCommand.ExecuteAsync(null);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Attempts.DeleteBatchCalls.Count == 1);
        Assert.That(fx.Host.Attempts.DeleteBatchCalls[0],
            Is.EquivalentTo(new[] { rows[0].Id, rows[2].Id }));
        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Panel.Selection.SelectedCount == 0);
    }

    [Test]
    public async Task DeleteSelectedAttempts_Cancelled_DoesNotCallService()
    {
        await using var fx = await CreatePanelAsync();
        fx.Host.Panel.ConfirmAsync = (_, _) => Task.FromResult(false);
        var row = fx.Host.Panel.Attempts[0];
        fx.Host.Panel.ToggleRowSelection(row, isShiftHeld: false);

        await fx.Host.Panel.DeleteSelectedAttemptsCommand.ExecuteAsync(null);

        Assert.That(fx.Host.Attempts.DeleteBatchCalls, Is.Empty);
        Assert.That(fx.Host.Panel.Selection.SelectedCount, Is.EqualTo(1));
    }

    [Test]
    public async Task Selection_ClearedWhenSwitchingRunAndErrorAnalysis()
    {
        await using var fx = await CreatePanelAsync();
        var row = fx.Host.Panel.Attempts[0];
        fx.Host.Panel.ToggleRowSelection(row, isShiftHeld: false);

        fx.Host.Panel.SelectRunByIdCommand.Execute(fx.FirstRun.Id);

        await AttemptsPanelTestHost.WaitForAsync(() => fx.Host.Panel.Selection.SelectedCount == 0);

        var firstRow = fx.Host.Panel.Attempts[0];
        fx.Host.Panel.ToggleRowSelection(firstRow, isShiftHeld: false);
        Assert.That(fx.Host.Panel.Selection.SelectedCount, Is.EqualTo(1));

        fx.Host.Panel.ShowErrorAnalysisViewCommand.Execute(null);

        Assert.That(fx.Host.Panel.Selection.SelectedCount, Is.EqualTo(0));
        Assert.That(fx.Host.Panel.ShowSelectionBar, Is.False);
    }

    [Test]
    public async Task PanelReconcile_PreservesSelectionAcrossRowReplacement()
    {
        await using var fx = await CreatePanelAsync();
        var row = fx.Host.Panel.Attempts[0];
        fx.Host.Panel.ToggleRowSelection(row, isShiftHeld: false);
        var replacement = Row(row.Id, row.FullName, fx.ActiveRun.Id, submitted: true);
        fx.Host.Panel.Attempts[0] = replacement;

        fx.Host.Panel.ApplyRowRunActions();

        Assert.That(replacement.IsSelected, Is.True);
        Assert.That(fx.Host.Panel.Selection.SelectedCount, Is.EqualTo(1));
        Assert.That(replacement.CanMoveToRun, Is.True);
    }

    private static QuizRunSummary Run(
        Guid quizId,
        string name,
        bool active,
        int attempts,
        Guid? id = null) =>
        new(id ?? Guid.NewGuid(), quizId, name, T0, active, attempts, 0, T0);

    private static List<QuizRunSummary> Runs()
    {
        var quizId = Guid.NewGuid();
        return
        [
            Run(quizId, "5 «А»", active: false, attempts: 1),
            Run(quizId, "5 «Б»", active: true, attempts: 2),
        ];
    }

    private static List<QuizAttemptRowViewModel> Rows(List<QuizRunSummary> runs)
    {
        return
        [
            Row(Guid.NewGuid(), "Ann", runs[0].Id),
            Row(Guid.NewGuid(), "Bob", runs[0].Id),
            Row(Guid.NewGuid(), "Cara", runs[1].Id),
        ];
    }

    private static QuizAttemptRowViewModel Row(
        Guid id,
        string fullName,
        Guid runId,
        bool submitted = false) =>
        new(new QuizAttemptSummary(
            id,
            fullName,
            submitted ? QuizAttemptStatus.Submitted : QuizAttemptStatus.Opened,
            T0,
            submitted ? T0.AddMinutes(4) : null,
            Correct: submitted ? 3 : null,
            Total: submitted ? 5 : null,
            RunId: runId));

    private sealed class PanelFixture(
        AttemptsPanelTestHost host,
        QuizContent quiz,
        QuizRunSummary firstRun,
        QuizRunSummary activeRun) : IAsyncDisposable
    {
        public AttemptsPanelTestHost Host { get; } = host;

        public QuizContent Quiz { get; } = quiz;

        public QuizRunSummary FirstRun { get; } = firstRun;

        public QuizRunSummary ActiveRun { get; } = activeRun;

        public async ValueTask DisposeAsync() => await Host.DisposeAsync();
    }

    private static async Task<PanelFixture> CreatePanelAsync()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("SelectionQuiz");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);
        var firstRun = Run(quiz.Id, "5 «А»", active: false, attempts: 1);
        var activeRun = Run(quiz.Id, "5 «Б»", active: true, attempts: 3);
        host.Runs.Seed(quiz.Id, new QuizRunsOverview([firstRun, activeRun], T0));

        attempts.Seed(
            quiz.Id,
            FakeQuizAttemptService.Summary("Ann", T0, firstRun.Id),
            FakeQuizAttemptService.Summary("Zoe", T0.AddMinutes(1), activeRun.Id),
            FakeQuizAttemptService.Summary("Bob", T0.AddMinutes(2), activeRun.Id),
            FakeQuizAttemptService.Summary("Cara", T0.AddMinutes(3), activeRun.Id));

        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => host.Panel.Attempts.Count == 3);
        return new PanelFixture(host, quiz, firstRun, activeRun);
    }
}
