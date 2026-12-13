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
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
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
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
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
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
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
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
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
        Click(window, bulkMove, Center(bulkMove));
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
        Assert.That(runStub.MoveBatchCalls[0].AttemptIds.Distinct().Count(), Is.EqualTo(2));
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(0));
        Assert.That(panel.ShowSelectionBar, Is.False);
        Assert.That(bar.IsVisible, Is.False);

        // The same popover also creates a new group from the selection bar.
        var newGroupIds = panel.Attempts.Take(2).Select(row => row.Id).ToList();
        var freshCheckBoxes = window.GetVisualDescendants().OfType<CheckBox>()
            .Where(checkBox => checkBox.Classes.Contains("attempt-select-box"))
            .ToList();
        Click(window, freshCheckBoxes[0], Center(freshCheckBoxes[0]));
        Click(window, freshCheckBoxes[1], Center(freshCheckBoxes[1]));
        await WaitForAsync(() => panel.Selection.SelectedCount == 2);

        Click(window, bulkMove, Center(bulkMove));
        await WaitForAsync(() => Popover(window) is not null);
        var newGroupBox = Popover(window)!.GetVisualDescendants().OfType<TextBox>().Single();
        Dispatcher.UIThread.RunJobs();
        Assert.That(window.FocusManager?.GetFocusedElement(), Is.SameAs(newGroupBox),
            "Selection-bar move popover should focus its new-group input automatically on open");
        newGroupBox.Text = "Поздние";
        Dispatcher.UIThread.RunJobs();
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await WaitForAsync(() => runStub.MoveToNewRunCalls.Count == 1);

        Assert.That(runStub.MoveToNewRunCalls[0].AttemptIds, Is.EquivalentTo(newGroupIds));
        Assert.That(runStub.MoveToNewRunCalls[0].Name, Is.EqualTo("Поздние"));
    }

    [AvaloniaTest]
    public void MultiSelect_ToggleRow_DoesNotShiftAttemptsListVertically()
    {
        using var host = new EditorTestHost();
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out _, out _, out _);

        var (view, window) = ShowPanel(panel);
        var toolbar = view.FindControl<Border>("ResultsViewToolbar")
            ?? throw new AssertionException("ResultsViewToolbar should exist.");
        var selectionBar = view.FindControl<QuizAttemptSelectionBar>("SelectionBar")
            ?? throw new AssertionException("SelectionBar should exist.");
        Assert.That(panel.ShowSelectionBar, Is.False);
        Assert.That(toolbar.IsVisible, Is.True);
        Assert.That(selectionBar.IsVisible, Is.False);

        var beforeY = AttemptBorder(window, panel.Attempts[0])
            .TranslatePoint(new Point(0, 0), window)!.Value.Y;

        var checkBoxes = window.GetVisualDescendants().OfType<CheckBox>()
            .Where(checkBox => checkBox.Classes.Contains("attempt-select-box"))
            .ToList();
        Click(window, checkBoxes[0], Center(checkBoxes[0]));
        Dispatcher.UIThread.RunJobs();

        Assert.That(panel.ShowSelectionBar, Is.True);
        Assert.That(toolbar.IsVisible, Is.False);
        Assert.That(selectionBar.IsVisible, Is.True);
        var selectedY = AttemptBorder(window, panel.Attempts[0])
            .TranslatePoint(new Point(0, 0), window)!.Value.Y;
        Assert.That(Math.Abs(selectedY - beforeY), Is.LessThanOrEqualTo(0.01),
            $"Selecting a row must not move the attempts list (before={beforeY}, selected={selectedY}).");

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.That(panel.ShowSelectionBar, Is.False);
        Assert.That(toolbar.IsVisible, Is.True);
        Assert.That(selectionBar.IsVisible, Is.False);
        var restoredY = AttemptBorder(window, panel.Attempts[0])
            .TranslatePoint(new Point(0, 0), window)!.Value.Y;
        Assert.That(Math.Abs(restoredY - beforeY), Is.LessThanOrEqualTo(0.01),
            $"Clearing selection must restore the attempts list position (before={beforeY}, restored={restoredY}).");

        Click(window, checkBoxes[0], Center(checkBoxes[0]));
        Dispatcher.UIThread.RunJobs();
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(1));

        var clearButton = selectionBar.FindControl<Button>("ClearSelectionButton")!;
        Click(window, clearButton, Center(clearButton));
        Dispatcher.UIThread.RunJobs();

        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(0), "«×» should clear selection");
        Assert.That(panel.ShowSelectionBar, Is.False);
    }

    [AvaloniaTest]
    public void MultiSelect_NarrowPane_SelectionActionsClipInsteadOfOverlappingClear()
    {
        using var host = new EditorTestHost();
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out _, out _, out _);

        // 560px stands in for a results pane squeezed by the tree pane at
        // MainWindow.MinWidth (or after dragging the splitter): the compact
        // ghost selection bar (~290px) now fits without clipping, and only
        // an extreme squeeze (220px below) still clips inside its scroller
        // instead of overlapping the «×» clear button.
        var (view, window) = ShowPanel(panel, width: 560);
        var bar = view.FindControl<QuizAttemptSelectionBar>("SelectionBar")
            ?? throw new AssertionException("SelectionBar should exist.");
        var scroller = bar.FindControl<ScrollViewer>("SelectionActionsScroller")
            ?? throw new AssertionException("SelectionActionsScroller should exist.");
        var clearButton = bar.FindControl<Button>("ClearSelectionButton")
            ?? throw new AssertionException("ClearSelectionButton should exist.");

        var checkBoxes = window.GetVisualDescendants().OfType<CheckBox>()
            .Where(checkBox => checkBox.Classes.Contains("attempt-select-box"))
            .ToList();
        Click(window, checkBoxes[0], Center(checkBoxes[0]));
        Dispatcher.UIThread.RunJobs();

        Assert.That(panel.ShowSelectionBar, Is.True);
        Assert.That(scroller.Extent.Width, Is.LessThanOrEqualTo(scroller.Viewport.Width + 0.01),
            $"Compact bar should fit at 560px without clipping (extent={scroller.Extent.Width}, viewport={scroller.Viewport.Width}).");
        var selectionPill = bar.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("selection-bar"));
        Assert.That(selectionPill.Bounds.Width, Is.LessThan(window.Bounds.Width * 0.75),
            $"Selection pill should hug its actions instead of stretching across the pane (pill width={selectionPill.Bounds.Width}, window width={window.Bounds.Width}).");
        var clearRight = clearButton
            .TranslatePoint(new Point(clearButton.Bounds.Width, 0), window)!.Value.X;
        var scrollerLeft = scroller.TranslatePoint(new Point(0, 0), window)!.Value.X;
        Assert.That(clearRight, Is.LessThanOrEqualTo(scrollerLeft + 0.01),
            $"«×» must end before actions start (clear right={clearRight}, actions left={scrollerLeft}).");

        window.Width = 220;
        Dispatcher.UIThread.RunJobs();
        Assert.That(scroller.Extent.Width, Is.GreaterThan(scroller.Viewport.Width),
            "Extremely narrow pane should overflow the actions scroller (extent > viewport).");
        var squeezedClearRight = clearButton
            .TranslatePoint(new Point(clearButton.Bounds.Width, 0), window)!.Value.X;
        var squeezedScrollerLeft = scroller.TranslatePoint(new Point(0, 0), window)!.Value.X;
        Assert.That(squeezedClearRight, Is.LessThanOrEqualTo(squeezedScrollerLeft + 0.01),
            $"«×» must end before clipped actions start (clear right={squeezedClearRight}, actions left={squeezedScrollerLeft}).");
    }

    [AvaloniaTest]
    public void RowCheckBox_SpaceAfterShiftTap_TogglesSingleRow()
    {
        using var host = new EditorTestHost();
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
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
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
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

    [AvaloniaTest]
    public void OverflowFlyout_ClickItem_SelectsOverflowRun()
    {
        using var host = new EditorTestHost();
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var runs = Enumerable.Range(1, 6)
            .Select(i => new QuizRunSummary(Guid.NewGuid(), quizId, $"Группа {i}", T0.AddDays(-i), i == 1, i, 0, T0))
            .ToList();
        panel.RunsController.ApplyOverview(quizId, new QuizRunsOverview(runs, T0));
        panel.Attempts.Add(Row("Иванов Иван", runs[0].Id, T0));
        panel.HasAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunActions();

        var (_, window) = ShowPanel(panel);
        Assert.That(panel.RunsController.OverflowItems.Select(item => item.RunId),
            Is.EqualTo(runs.Skip(4).Select(run => run.Id)));

        var overflowButton = window.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Name == "RunOverflowButton");
        var flyout = overflowButton.Flyout as MenuFlyout
            ?? throw new AssertionException("RunOverflowButton should use MenuFlyout");
        flyout.ShowAt(overflowButton);
        Dispatcher.UIThread.RunJobs();

        var targetItem = window.GetVisualDescendants().OfType<MenuItem>()
            .Single(item => item.Header?.ToString()
                ?.StartsWith("Группа 5", StringComparison.Ordinal) == true);
        Click(window, targetItem, Center(targetItem));

        Assert.That(panel.RunsController.SelectedRunId, Is.EqualTo(runs[4].Id));
        Assert.That(panel.RunsController.VisibleChips.Select(chip => chip.RunId),
            Does.Contain(runs[4].Id));
    }

    private static ServiceProvider BuildProvider(
        FakeQuizRunService runs,
        FakeQuizAttemptService attempts) =>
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
        QuizAttemptsPanelViewModel panel,
        double width = 1100)
    {
        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window { Width = width, Height = 560, Content = view };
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
}
