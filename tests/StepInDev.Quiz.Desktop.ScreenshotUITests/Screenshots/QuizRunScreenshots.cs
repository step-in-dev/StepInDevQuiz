using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

/// <summary>
/// Visual evidence for the «Группы» run strip in the Results panel.
/// Run with <c>STEPINDEV_SCREENSHOT_DIR</c> set to get PNGs.
/// </summary>
[TestFixture]
public sealed class QuizRunScreenshots
{
    private static readonly DateTimeOffset Day = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);

    [AvaloniaTest]
    public void Results_RunsAllGrouped()
    {
        using var host = new EditorTestHost();
        // Standalone panel with no selected quiz so poll sync does not wipe seeded rows.
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var activeRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «Б»", Day, true, 2, 1, Day.AddMinutes(16));
        var firstRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «А» (1 гр.)", Day.AddDays(-2), false, 2, 2,
            Day.AddDays(-2).AddMinutes(24));
        var secondRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «А» (2 гр.)", Day.AddDays(-1), false, 1, 1,
            Day.AddDays(-1).AddMinutes(10));
        // Production order: active first, then CreatedAt descending.
        panel.RunsController.ApplyOverview(
            quizId,
            new QuizRunsOverview(
                [activeRun, secondRun, firstRun],
                Day.AddMinutes(16)));
        panel.RunsController.Select(null);

        // Rows in grouped display order (OpenedAt descending within each group).
        panel.Attempts.Add(Row("Сидоров Пётр", activeRun.Id, Day.AddMinutes(12)));
        panel.Attempts.Add(Row("Иванов Иван", activeRun.Id, Day.AddMinutes(2), submitted: true));
        panel.Attempts.Add(Row("Козлова Мария", secondRun.Id, Day.AddDays(-1).AddMinutes(2), submitted: true));
        panel.Attempts.Add(Row("Волков Олег", firstRun.Id, Day.AddDays(-2).AddMinutes(20), submitted: true));
        panel.Attempts.Add(Row("Петрова Анна", firstRun.Id, Day.AddDays(-2).AddMinutes(2), submitted: true));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunState();

        var window = new Window
        {
            Width = 1100,
            Height = 520,
            Content = new QuizAttemptsPanelView { DataContext = panel },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-runs-all-grouped"));
    }

    [AvaloniaTest]
    public void Results_DragOverGroupRow()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var activeRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «Б»", Day, true, 2, 1, Day.AddMinutes(16));
        var firstRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «А» (1 гр.)", Day.AddDays(-2), false, 2, 2,
            Day.AddDays(-2).AddMinutes(24));
        var secondRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «А» (2 гр.)", Day.AddDays(-1), false, 1, 1,
            Day.AddDays(-1).AddMinutes(10));
        panel.RunsController.ApplyOverview(
            quizId,
            new QuizRunsOverview(
                [activeRun, secondRun, firstRun],
                Day.AddMinutes(16)));
        panel.RunsController.Select(null);

        panel.Attempts.Add(Row("Сидоров Пётр", activeRun.Id, Day.AddMinutes(12)));
        panel.Attempts.Add(Row("Иванов Иван", activeRun.Id, Day.AddMinutes(2), submitted: true));
        panel.Attempts.Add(Row("Козлова Мария", secondRun.Id, Day.AddDays(-1).AddMinutes(2), submitted: true));
        panel.Attempts.Add(Row("Волков Олег", firstRun.Id, Day.AddDays(-2).AddMinutes(20), submitted: true));
        panel.Attempts.Add(Row("Петрова Анна", firstRun.Id, Day.AddDays(-2).AddMinutes(2), submitted: true));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunState();

        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window
        {
            Width = 1100,
            Height = 520,
            Content = view,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var sidorov = panel.Attempts.Single(row => row.FullName == "Сидоров Пётр");
        var petrova = panel.Attempts.Single(row => row.FullName == "Петрова Анна");
        view.DragDropHandler.BeginActiveDrag([sidorov]);
        var targetBorder = window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("attempt-item")
                && ReferenceEquals(border.DataContext, petrova));
        var overlayHost = view.FindControl<Panel>("DragOverlayHost")
            ?? throw new AssertionException("DragOverlayHost should exist.");
        var pointer = targetBorder.TranslatePoint(
                new Point(targetBorder.Bounds.Width / 2, targetBorder.Bounds.Height / 2),
                overlayHost)
            ?? throw new AssertionException("Could not translate target row point.");
        Assert.That(
            view.DragDropHandler.UpdateDragOverPreview(targetBorder, pointer),
            Is.EqualTo(DragDropEffects.Move));
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-drag-over-group-row"));
    }

    [AvaloniaTest]
    public void Results_RunsArchived()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var activeRun = Summary(quizId, "5 «Б»", Day, active: true, attempts: 4);
        var archivedRun = Summary(quizId, "5 «А»", Day.AddDays(-1), active: false, attempts: 4);
        var thirdRun = Summary(quizId, "5 «В»", Day.AddDays(-2), active: false, attempts: 7);
        var fourthRun = Summary(quizId, "6 «А»", Day.AddDays(-3), active: false, attempts: 9);
        var fifthRun = Summary(quizId, "6 «Б»", Day.AddDays(-4), active: false, attempts: 3);
        panel.RunsController.ApplyOverview(
            quizId,
            new QuizRunsOverview(
                [activeRun, archivedRun, thirdRun, fourthRun, fifthRun],
                Day));
        panel.RunsController.Select(archivedRun.Id);

        // OpenedAt descending, as in the production single-group listing.
        panel.Attempts.Add(Row("Козлова Мария", archivedRun.Id, Day.AddMinutes(40)));
        panel.Attempts.Add(Row("Сидоров Пётр", archivedRun.Id, Day.AddMinutes(35), submitted: true));
        panel.Attempts.Add(Row("Петрова Анна", archivedRun.Id, Day.AddMinutes(5), submitted: true));
        panel.Attempts.Add(Row("Иванов Иван", archivedRun.Id, Day));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunState();

        var window = new Window
        {
            Width = 1100,
            Height = 560,
            Content = new QuizAttemptsPanelView { DataContext = panel },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-runs-archived"));
    }

    [AvaloniaTest]
    public void Results_RunsWrappedNarrow()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var activeRun = Summary(quizId, "5 «Б»", Day, active: true, attempts: 4);
        var archivedRun = Summary(quizId, "8А (1 подгруппа)", Day.AddDays(-1), active: false, attempts: 12);
        var thirdRun = Summary(quizId, "8А (2 подгруппа)", Day.AddDays(-2), active: false, attempts: 9);
        var fourthRun = Summary(quizId, "8Б (1 подгруппа)", Day.AddDays(-3), active: false, attempts: 7);
        var fifthRun = Summary(quizId, "8Б (2 подгруппа)", Day.AddDays(-4), active: false, attempts: 5);
        panel.RunsController.ApplyOverview(
            quizId,
            new QuizRunsOverview(
                [activeRun, archivedRun, thirdRun, fourthRun, fifthRun],
                Day));
        panel.RunsController.Select(archivedRun.Id);

        panel.Attempts.Add(Row("Козлова Мария", archivedRun.Id, Day.AddMinutes(40)));
        panel.Attempts.Add(Row("Сидоров Пётр", archivedRun.Id, Day.AddMinutes(35), submitted: true));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunState();

        var window = new Window
        {
            Width = 520,
            Height = 460,
            Content = new QuizAttemptsPanelView { DataContext = panel },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-runs-wrapped-narrow"));
    }

    [AvaloniaTest]
    public void Results_RunsSelectionBar()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var activeRun = Summary(quizId, "5 «Б»", Day, active: true, attempts: 4);
        var archivedRun = Summary(quizId, "5 «А»", Day.AddDays(-1), active: false, attempts: 3);
        panel.RunsController.ApplyOverview(
            quizId,
            new QuizRunsOverview([activeRun, archivedRun], Day));
        panel.Attempts.Add(Row("Иванов Иван", activeRun.Id, Day, submitted: true));
        panel.Attempts.Add(Row("Петрова Анна", activeRun.Id, Day.AddMinutes(5), submitted: true));
        panel.Attempts.Add(Row("Сидоров Пётр", activeRun.Id, Day.AddMinutes(10), submitted: true));
        panel.Attempts.Add(Row("Козлова Мария", activeRun.Id, Day.AddMinutes(15)));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunState();
        panel.ToggleRowSelection(panel.Attempts[0], isShiftHeld: false);
        panel.ToggleRowSelection(panel.Attempts[2], isShiftHeld: false);

        var window = new Window
        {
            Width = 1100,
            Height = 520,
            Content = new QuizAttemptsPanelView { DataContext = panel },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-runs-selection-bar"));
    }

    [AvaloniaTest]
    public void Results_RunsSelectionBarNarrow()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var activeRun = Summary(quizId, "5 «Б»", Day, active: true, attempts: 4);
        var archivedRun = Summary(quizId, "5 «А»", Day.AddDays(-1), active: false, attempts: 3);
        panel.RunsController.ApplyOverview(
            quizId,
            new QuizRunsOverview([activeRun, archivedRun], Day));
        panel.Attempts.Add(Row("Иванов Иван", activeRun.Id, Day, submitted: true));
        panel.Attempts.Add(Row("Петрова Анна", activeRun.Id, Day.AddMinutes(5), submitted: true));
        panel.Attempts.Add(Row("Сидоров Пётр", activeRun.Id, Day.AddMinutes(10), submitted: true));
        panel.Attempts.Add(Row("Козлова Мария", activeRun.Id, Day.AddMinutes(15)));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunState();
        panel.ToggleRowSelection(panel.Attempts[0], isShiftHeld: false);
        panel.ToggleRowSelection(panel.Attempts[2], isShiftHeld: false);

        // ~620px stands in for the results pane at MainWindow.MinWidth with the
        // 280px tree pane beside it: the compact ghost selection bar now fits
        // cleanly without clipping at this width.
        var window = new Window
        {
            Width = 620,
            Height = 520,
            Content = new QuizAttemptsPanelView { DataContext = panel },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-runs-selection-bar-narrow"));
    }

    [AvaloniaTest]
    public void Results_RunsMovePopover()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var activeRun = Summary(quizId, "5 «Б»", Day, active: true, attempts: 3);
        var archivedRun = Summary(quizId, "5 «А»", Day.AddDays(-1), active: false, attempts: 4);
        var thirdRun = Summary(quizId, "5 «В»", Day.AddDays(-2), active: false, attempts: 2);
        panel.RunsController.ApplyOverview(
            quizId,
            new QuizRunsOverview([activeRun, archivedRun, thirdRun], Day));
        panel.Attempts.Add(Row("Иванов Иван", activeRun.Id, Day, submitted: true));
        panel.Attempts.Add(Row("Петрова Анна", activeRun.Id, Day.AddMinutes(5), submitted: true));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunState();
        panel.ToggleRowSelection(panel.Attempts[0], isShiftHeld: false);

        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window { Width = 1100, Height = 520, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var selectionBar = view.FindControl<QuizAttemptSelectionBar>("SelectionBar")
            ?? throw new AssertionException("SelectionBar should exist");
        var bulkMoveButton = selectionBar.FindControl<Button>("BulkMoveButton")
            ?? throw new AssertionException("BulkMoveButton should exist");
        var popover = new AttemptMovePopover();
        var flyout = new Flyout
        {
            Content = popover,
            Placement = PlacementMode.BottomEdgeAlignedLeft,
        };
        popover.Configure(panel, [panel.Attempts[0]], flyout.Hide);
        flyout.ShowAt(bulkMoveButton);
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-runs-move-popover"));
    }

    [AvaloniaTest]
    public void Results_RunsMovePopoverMulti()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var activeRun = Summary(quizId, "5 «Б»", Day, active: true, attempts: 3);
        var archivedRun = Summary(quizId, "5 «А»", Day.AddDays(-1), active: false, attempts: 4);
        var thirdRun = Summary(quizId, "5 «В»", Day.AddDays(-2), active: false, attempts: 2);
        panel.RunsController.ApplyOverview(
            quizId,
            new QuizRunsOverview([activeRun, archivedRun, thirdRun], Day));
        panel.RunsController.Select(archivedRun.Id);
        panel.Attempts.Add(Row("Иванов Иван", archivedRun.Id, Day, submitted: true));
        panel.Attempts.Add(Row("Петрова Анна", archivedRun.Id, Day.AddMinutes(5), submitted: true));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunState();
        panel.ToggleRowSelection(panel.Attempts[0], isShiftHeld: false);
        panel.ToggleRowSelection(panel.Attempts[1], isShiftHeld: false);

        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window { Width = 1100, Height = 520, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var selectionBar = view.FindControl<QuizAttemptSelectionBar>("SelectionBar")
            ?? throw new AssertionException("SelectionBar should exist");
        var bulkMoveButton = selectionBar.FindControl<Button>("BulkMoveButton")
            ?? throw new AssertionException("BulkMoveButton should exist");
        var popover = new AttemptMovePopover();
        var flyout = new Flyout
        {
            Content = popover,
            Placement = PlacementMode.BottomEdgeAlignedLeft,
        };
        popover.Configure(panel, [panel.Attempts[0], panel.Attempts[1]], flyout.Hide);
        flyout.ShowAt(bulkMoveButton);
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-runs-move-popover-multi"));
    }

    [AvaloniaTest]
    public void Results_AttemptRowContextMenu()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var activeRun = Summary(quizId, "5 «Б»", Day, active: true, attempts: 3);
        var archivedRun = Summary(quizId, "5 «А»", Day.AddDays(-1), active: false, attempts: 2);
        panel.RunsController.ApplyOverview(
            quizId,
            new QuizRunsOverview([activeRun, archivedRun], Day));
        panel.Attempts.Add(Row("Иванов Иван", activeRun.Id, Day, submitted: true));
        panel.Attempts.Add(Row("Петрова Анна", activeRun.Id, Day.AddMinutes(5), submitted: true));
        panel.Attempts.Add(Row("Сидоров Пётр", activeRun.Id, Day.AddMinutes(10)));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunState();

        var window = new Window
        {
            Width = 1100,
            Height = 520,
            Content = new QuizAttemptsPanelView { DataContext = panel },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var firstRow = window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("attempt-item"));
        var nameCell = firstRow.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("attempt-row"));
        var point = nameCell.TranslatePoint(new Point(nameCell.Bounds.Width / 2, nameCell.Bounds.Height / 2), window)
            ?? throw new AssertionException("Could not translate name cell point");
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Right);
        window.MouseUp(point, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.That(firstRow.ContextMenu!.IsOpen, Is.True);

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-attempt-row-menu"));
    }

    private static QuizRunSummary Summary(
        Guid quizId,
        string name,
        DateTimeOffset createdAt,
        bool active,
        int attempts) =>
        new(Guid.NewGuid(), quizId, name, createdAt, active, attempts, attempts, createdAt);

    private static QuizAttemptRowViewModel Row(
        string fullName,
        Guid runId,
        DateTimeOffset openedAt,
        bool submitted = false) =>
        new(new QuizAttemptSummary(
            Guid.NewGuid(),
            fullName,
            submitted ? QuizAttemptStatus.Submitted : QuizAttemptStatus.Opened,
            openedAt,
            submitted ? openedAt.AddMinutes(4) : null,
            Correct: submitted ? 3 : null,
            Total: submitted ? 5 : null,
            RunId: runId));
}
