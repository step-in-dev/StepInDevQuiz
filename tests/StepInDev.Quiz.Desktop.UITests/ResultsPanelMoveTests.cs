using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

/// <summary>
/// Headless coverage for moving results between groups: the flat
/// «Перенести в группу…» popover (first-open regression), the multi-select
/// contextual bar, and drag-and-drop target resolution.
/// </summary>
[TestFixture]
public sealed class ResultsPanelMoveTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    [AvaloniaTest]
    public async Task RowContextMenu_MovePopover_ShowsAllTargetsOnFirstOpenAndMoves()
    {
        using var host = new EditorTestHost();
        var runStub = new StubQuizRunService();
        using var provider = BuildProvider(runStub, new StubQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out var activeRun, out var archivedRun, out _);
        var ivanov = panel.Attempts.Single(row => row.FullName == "Иванов Иван");

        var (_, window) = ShowPanel(panel);
        var border = AttemptBorder(window, ivanov);
        var menu = border.ContextMenu
            ?? throw new AssertionException("Attempt row should have a ContextMenu");

        // Very first open of this menu in the session.
        menu.Open(border);
        Dispatcher.UIThread.RunJobs();
        var moveItem = menu.Items.OfType<MenuItem>()
            .Single(item => item.Header?.ToString() == "Перенести в группу…");
        Assert.That(moveItem.Items, Is.Empty, "Move must not use a cascading submenu");
        Click(window, moveItem, Center(moveItem));
        await WaitForAsync(() => Popover(window) is not null);

        var popover = Popover(window)!;
        var targetButtons = popover.GetVisualDescendants().OfType<Button>()
            .Where(button => button.Classes.Contains("move-target-item"))
            .ToList();
        Assert.That(targetButtons, Has.Count.EqualTo(2));
        var labels = targetButtons
            .Select(button => button.GetVisualDescendants().OfType<TextBlock>()
                .Select(text => text.Text).FirstOrDefault())
            .ToList();
        Assert.That(labels, Does.Contain("5 «А»").And.Contain("5 «В»"));

        var archivedTarget = targetButtons.Single(button =>
            button.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text == "5 «А»"));
        Click(window, archivedTarget, Center(archivedTarget));
        await WaitForAsync(() => runStub.MoveBatchCalls.Count == 1);

        Assert.That(runStub.MoveBatchCalls[0].AttemptIds, Is.EqualTo(new[] { ivanov.Id }));
        Assert.That(runStub.MoveBatchCalls[0].TargetRunId, Is.EqualTo(archivedRun.Id));
        Assert.That(activeRun.AttemptCount, Is.EqualTo(2));
    }

    [AvaloniaTest]
    public async Task MovePopover_InlineNewGroup_MovesToNewRun()
    {
        using var host = new EditorTestHost();
        var runStub = new StubQuizRunService();
        using var provider = BuildProvider(runStub, new StubQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out _, out _, out _);
        var ivanov = panel.Attempts.Single(row => row.FullName == "Иванов Иван");

        var (_, window) = ShowPanel(panel);
        var border = AttemptBorder(window, ivanov);
        var menu = border.ContextMenu!;
        menu.Open(border);
        Dispatcher.UIThread.RunJobs();
        var moveItem = menu.Items.OfType<MenuItem>()
            .Single(item => item.Header?.ToString() == "Перенести в группу…");
        Click(window, moveItem, Center(moveItem));
        await WaitForAsync(() => Popover(window) is not null);

        var box = Popover(window)!.GetVisualDescendants().OfType<TextBox>().Single();
        Dispatcher.UIThread.RunJobs();
        Assert.That(window.FocusManager?.GetFocusedElement(), Is.SameAs(box),
            "Move popover should focus its new-group input automatically on open");
        box.Text = "Опоздавшие";
        Dispatcher.UIThread.RunJobs();
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await WaitForAsync(() => runStub.MoveToNewRunCalls.Count == 1);

        Assert.That(runStub.MoveToNewRunCalls[0].AttemptIds, Is.EqualTo(new[] { ivanov.Id }));
        Assert.That(runStub.MoveToNewRunCalls[0].Name, Is.EqualTo("Опоздавшие"));
    }

    [AvaloniaTest]
    public async Task MovePopover_FromMultiSelectedRow_ShowsSelectedCountAndBatchMoves()
    {
        using var host = new EditorTestHost();
        var runStub = new StubQuizRunService();
        using var provider = BuildProvider(runStub, new StubQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out _, out var archivedRun, out _);

        var (_, window) = ShowPanel(panel);
        var checkBoxes = window.GetVisualDescendants().OfType<CheckBox>()
            .Where(checkBox => checkBox.Classes.Contains("attempt-select-box"))
            .ToList();
        Click(window, checkBoxes[0], Center(checkBoxes[0]));
        Click(window, checkBoxes[1], Center(checkBoxes[1]));
        Dispatcher.UIThread.RunJobs();
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(2));

        var firstRow = panel.Attempts[0];
        var border = AttemptBorder(window, firstRow);
        var menu = border.ContextMenu!;
        menu.Open(border);
        Dispatcher.UIThread.RunJobs();
        var moveItem = menu.Items.OfType<MenuItem>()
            .Single(item => item.Header?.ToString() == "Перенести в группу…");
        Click(window, moveItem, Center(moveItem));
        await WaitForAsync(() => Popover(window) is not null);

        var popover = Popover(window)!;
        Assert.That(
            popover.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text == "Выбрано: 2"),
            Is.True);
        var target = popover.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Classes.Contains("move-target-item")
                && button.GetVisualDescendants().OfType<TextBlock>()
                    .Any(text => text.Text == "5 «А»"));
        Click(window, target, Center(target));
        await WaitForAsync(() => runStub.MoveBatchCalls.Count == 1);

        Assert.That(runStub.MoveBatchCalls[0].TargetRunId, Is.EqualTo(archivedRun.Id));
        Assert.That(runStub.MoveBatchCalls[0].AttemptIds,
            Is.EquivalentTo(new[] { panel.Attempts[0].Id, panel.Attempts[1].Id }));
    }

    [AvaloniaTest]
    public async Task MultiSelect_BarAppearsAndBatchMoves_EscapeClears()
    {
        using var host = new EditorTestHost();
        var runStub = new StubQuizRunService();
        using var provider = BuildProvider(runStub, new StubQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out _, out var archivedRun, out _);

        var openAnswersCalled = false;
        panel.ShowAnswers = _ => openAnswersCalled = true;

        var (_, window) = ShowPanel(panel);
        var checkBoxes = window.GetVisualDescendants().OfType<CheckBox>()
            .Where(checkBox => checkBox.Classes.Contains("attempt-select-box"))
            .ToList();
        Assert.That(checkBoxes, Has.Count.EqualTo(3));

        Click(window, checkBoxes[0], Center(checkBoxes[0]));
        Click(window, checkBoxes[1], Center(checkBoxes[1]));
        Dispatcher.UIThread.RunJobs();

        Assert.That(openAnswersCalled, Is.False, "Checkbox click must not open answers");
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(2));
        Assert.That(panel.ShowSelectionBar, Is.True);
        var bar = window.GetVisualDescendants().OfType<QuizAttemptSelectionBar>().Single();
        Assert.That(bar.IsVisible, Is.True);
        Assert.That(
            bar.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text == "Выбрано: 2"),
            Is.True);

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(0), "Escape should clear selection");

        Click(window, checkBoxes[0], Center(checkBoxes[0]));
        Click(window, checkBoxes[1], Center(checkBoxes[1]));
        Dispatcher.UIThread.RunJobs();
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(2));

        var bulkMove = bar.FindControl<Button>("BulkMoveButton")!;
        var flyout = bulkMove.Flyout as MenuFlyout
            ?? throw new AssertionException("BulkMoveButton should use MenuFlyout");
        flyout.ShowAt(bulkMove);
        Dispatcher.UIThread.RunJobs();
        var targetItem = window.GetVisualDescendants().OfType<MenuItem>()
                        .Single(item => item.Header?.ToString()
                ?.StartsWith("5 «А»", StringComparison.Ordinal) == true);
        Click(window, targetItem, Center(targetItem));
        await WaitForAsync(() => runStub.MoveBatchCalls.Count == 1);

        Assert.That(runStub.MoveBatchCalls[0].TargetRunId, Is.EqualTo(archivedRun.Id));
        Assert.That(runStub.MoveBatchCalls[0].AttemptIds.Distinct().Count(), Is.EqualTo(2));
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(0));

        Assert.That(panel.ShowSelectionBar, Is.False);
    }

    [AvaloniaTest]
    public void RowCheckBox_SpaceAfterShiftTap_TogglesSingleRow()
    {
        using var host = new EditorTestHost();
        var runStub = new StubQuizRunService();
        using var provider = BuildProvider(runStub, new StubQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out _, out _, out _);

        var (_, window) = ShowPanel(panel);
        var checkBoxes = window.GetVisualDescendants().OfType<CheckBox>()
            .Where(checkBox => checkBox.Classes.Contains("attempt-select-box"))
            .ToList();
        Click(window, checkBoxes[0], Center(checkBoxes[0]));
        Click(window, checkBoxes[1], Center(checkBoxes[1]));
        Click(window, checkBoxes[2], Center(checkBoxes[2]));
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(3));

        // Tap and release Shift alone, then toggle the middle row with Space:
        // this must be a single-row toggle, not a Shift-range deselect.
        window.KeyPressQwerty(PhysicalKey.ShiftLeft, RawInputModifiers.Shift);
        window.KeyReleaseQwerty(PhysicalKey.ShiftLeft, RawInputModifiers.None);
        checkBoxes[1].Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.That(window.FocusManager?.GetFocusedElement(), Is.SameAs(checkBoxes[1]));
        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.That(panel.Attempts.Select(row => row.IsSelected).ToList(),
            Is.EqualTo(new List<bool> { true, false, true }));
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(2));
    }

    [AvaloniaTest]
    public async Task DragDrop_ResolvesChipDividerAndNewRunTargets()
    {
        using var host = new EditorTestHost();
        var runStub = new StubQuizRunService();
        using var provider = BuildProvider(runStub, new StubQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out var activeRun, out var archivedRun, out _);
        var ivanov = panel.Attempts.Single(row => row.FullName == "Иванов Иван");

        var (view, window) = ShowPanel(panel);
        var handler = view.DragDropHandler;

        handler.BeginActiveDrag([ivanov]);
        var archivedChip = ChipBorder(window, archivedRun.Id);
        Assert.That(handler.TryResolveDropTarget(archivedChip, out var archivedTarget), Is.True);
        Assert.That(archivedTarget.IsAllowed, Is.True);
        Assert.That(archivedTarget.TargetRunId, Is.EqualTo(archivedRun.Id));
        Assert.That(archivedTarget.Subtitle, Is.EqualTo("В группу «5 «А»»"));

        var activeChip = ChipBorder(window, activeRun.Id);
        Assert.That(handler.TryResolveDropTarget(activeChip, out var activeTarget), Is.True);
        Assert.That(activeTarget.IsAllowed, Is.False);
        Assert.That(activeTarget.Subtitle, Is.EqualTo("Уже в этой группе"));

        var allChip = window.GetVisualDescendants().OfType<Border>()
            .Single(border => ToolTip.GetTip(border)?.ToString()
                == "Показать попытки всех групп вместе");
        Assert.That(handler.TryResolveDropTarget(allChip, out _), Is.False);

        await handler.DropOnTargetAsync(archivedTarget);
        Assert.That(runStub.MoveBatchCalls, Has.Count.EqualTo(1));
        Assert.That(runStub.MoveBatchCalls[0].AttemptIds, Is.EqualTo(new[] { ivanov.Id }));
        Assert.That(runStub.MoveBatchCalls[0].TargetRunId, Is.EqualTo(archivedRun.Id));

        // Divider in «Все» and the «+ Новая группа» drop target.
        handler.BeginActiveDrag([ivanov]);
        panel.RunsController.Select(null);
        panel.ApplyRowRunActions();
        Dispatcher.UIThread.RunJobs();
        var divider = window.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Classes.Contains("run-group-divider")
                && button.IsVisible
                && button.DataContext is QuizAttemptRowViewModel { RunId: var runId }
                && runId == archivedRun.Id);
        Assert.That(handler.TryResolveDropTarget(divider, out var dividerTarget), Is.True);
        Assert.That(dividerTarget.IsAllowed, Is.True);
        Assert.That(dividerTarget.TargetRunId, Is.EqualTo(archivedRun.Id));

        var newRunButton = window.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Name == "NewRunButton");
        Assert.That(handler.TryResolveDropTarget(newRunButton, out var newRunTarget), Is.True);
        Assert.That(newRunTarget.IsNewRun, Is.True);
        Assert.That(newRunTarget.IsAllowed, Is.True);

        await handler.DropOnTargetAsync(newRunTarget);
        Dispatcher.UIThread.RunJobs();
        var box = window.GetVisualDescendants().OfType<TextBox>().Single();
        box.Text = "Дроп группа";
        box.Focus();
        Dispatcher.UIThread.RunJobs();
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await WaitForAsync(() => runStub.MoveToNewRunCalls.Count == 1);

        Assert.That(runStub.MoveToNewRunCalls[0].AttemptIds, Is.EqualTo(new[] { ivanov.Id }));
        Assert.That(runStub.MoveToNewRunCalls[0].Name, Is.EqualTo("Дроп группа"));
    }

    private static ServiceProvider BuildProvider(
        StubQuizRunService runs,
        StubQuizAttemptService attempts) =>
        new ServiceCollection()
            .AddScoped<IQuizRunService>(_ => runs)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .AddSingleton<IUiPreferencesStore>(_ => new FakeUiPreferencesStore())
            .BuildServiceProvider();

    private static QuizAttemptsPanelViewModel CreatePanel(
        EditorTestHost host,
        out QuizRunSummary activeRun,
        out QuizRunSummary archivedRun,
        out QuizRunSummary thirdRun)
    {
        var quizId = Guid.NewGuid();
        activeRun = new QuizRunSummary(Guid.NewGuid(), quizId, "5 «Б»", T0, true, 2, 0, T0);
        archivedRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «А»", T0.AddDays(-1), false, 1, 0, T0);
        thirdRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «В»", T0.AddDays(-2), false, 1, 0, T0);
        var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        panel.RunsController.ApplyOverview(
            quizId, new QuizRunsOverview([activeRun, archivedRun, thirdRun], T0));
        panel.Attempts.Add(Row("Иванов Иван", activeRun.Id, T0));
        panel.Attempts.Add(Row("Петров Пётр", activeRun.Id, T0.AddMinutes(1)));
        panel.Attempts.Add(Row("Сидоров Сидор", archivedRun.Id, T0.AddMinutes(2)));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunActions();
        return panel;
    }

    private static (QuizAttemptsPanelView View, Window Window) ShowPanel(
        QuizAttemptsPanelViewModel panel)
    {
        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window { Width = 1100, Height = 560, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (view, window);
    }

    private static AttemptMovePopover? Popover(Window window) =>
        window.GetVisualDescendants().OfType<AttemptMovePopover>().FirstOrDefault();

    private static Border AttemptBorder(Window window, QuizAttemptRowViewModel row) =>
        window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("attempt-item")
                && ReferenceEquals(border.DataContext, row));

    private static Border ChipBorder(Window window, Guid runId) =>
        window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("run-chip")
                && border.DataContext is QuizRunChipViewModel chip
                && chip.RunId == runId);

    private static QuizAttemptRowViewModel Row(string fullName, Guid runId, DateTimeOffset openedAt) =>
        new(new QuizAttemptSummary(
            Guid.NewGuid(),
            fullName,
            Domain.Attempts.QuizAttemptStatus.Submitted,
            openedAt,
            openedAt.AddMinutes(4),
            Correct: 3,
            Total: 5,
            RunId: runId));

    private static Point Center(Visual visual) =>
        new(Math.Max(visual.Bounds.Width / 2, 4), Math.Max(visual.Bounds.Height / 2, 4));

    private static void Click(Window window, Visual target, Point clickInTarget)
    {
        var clickInWindow = target.TranslatePoint(clickInTarget, window)
            ?? throw new AssertionException("Click point should map onto the window.");
        window.MouseMove(clickInWindow);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            Dispatcher.UIThread.RunJobs();
            if (condition())
            {
                return;
            }

            await Task.Delay(10);
        }

        Assert.Fail("Timed out waiting for the expected UI state.");
    }

    private sealed class StubQuizRunService : IQuizRunService
    {
        public List<(IReadOnlyList<Guid> AttemptIds, Guid TargetRunId)> MoveBatchCalls { get; } = [];

        public List<(IReadOnlyList<Guid> AttemptIds, string? Name)> MoveToNewRunCalls { get; } = [];

        public Task<QuizRunsOverview> ListByQuizId(
            Guid quizId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new QuizRunsOverview([], null));

        public Task<QuizRunSummary> StartNewRun(
            Guid quizId,
            string? name,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new QuizRunSummary(
                Guid.NewGuid(), quizId, name ?? string.Empty,
                DateTimeOffset.UtcNow, true, 0, 0, null));

        public Task RenameRun(Guid runId, string? name, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task DeleteRun(Guid runId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SetActiveRun(Guid runId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task MoveAttempt(
            Guid attemptId,
            Guid targetRunId,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<int> MoveAttempts(
            IReadOnlyList<Guid> attemptIds,
            Guid targetRunId,
            CancellationToken cancellationToken = default)
        {
            MoveBatchCalls.Add((attemptIds.ToList(), targetRunId));
            return Task.FromResult(attemptIds.Distinct().Count());
        }

        public Task<QuizRunSplitResult> MoveAttemptsToNewRun(
            IReadOnlyList<Guid> attemptIds,
            string? name,
            CancellationToken cancellationToken = default)
        {
            MoveToNewRunCalls.Add((attemptIds.ToList(), name));
            return Task.FromResult(new QuizRunSplitResult(
                new QuizRunSummary(
                    Guid.NewGuid(), Guid.Empty, name ?? string.Empty,
                    DateTimeOffset.UtcNow, false, attemptIds.Count, 0, null),
                attemptIds.Count));
        }

        public Task<QuizRunSplitResult> SplitFromAttempt(
            Guid pivotAttemptId,
            string? name,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubQuizAttemptService : IQuizAttemptService
    {
        public Task<TakingSettingsResponse> GetTakingSettings(
            string code,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new TakingSettingsResponse(
                CollectStudentInfo: true, TimeLimitMinutes: 30, Practice: false));

        public Task<IReadOnlyList<QuizAttemptSummary>> ListByQuizId(
            Guid quizId,
            Guid? runId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<QuizAttemptSummary>>([]);

        public Task<CreateAttemptResponse> CreateAttempt(
            string code,
            CreateAttemptRequest request,
            string? clientIpAddress = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<QuizAttemptDetail> GetDetail(
            Guid attemptId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task DeleteAttempt(Guid attemptId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<int> DeleteAttempts(
            IReadOnlyList<Guid> attemptIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(attemptIds.Distinct().Count());

        public Task RenameAttempt(
            Guid attemptId,
            string fullName,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<QuizAttemptRegradeResult> OverrideQuestionGrade(
            Guid attemptId,
            Guid questionId,
            int? earnedPoints,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<AcceptOpenTextKeyResult> AcceptOpenTextAnswerForQuiz(
            Guid quizId,
            Guid questionId,
            string answerText,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
