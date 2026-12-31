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
/// Headless coverage for dragging student rows onto rows of another group
/// in the «Все» view: whole-group highlight, same-group suppression, and
/// mixed-group multi-row drags.
/// </summary>
[TestFixture]
public sealed class ResultsPanelDragDropTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
    private static readonly Point PreviewPoint = new(12, 12);

    [AvaloniaTest]
    public async Task DragOverOtherGroupRow_InAllView_ResolvesTargetHighlightsWholeGroupAndDrops()
    {
        using var host = new EditorTestHost();
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(
            host, out var activeRun, out var archivedRun, out var thirdRun);
        var ivanov = panel.Attempts.Single(row => row.FullName == "Иванов Иван");
        var archivedRows = RowsOf(panel, archivedRun.Id);
        var secondArchivedRow = archivedRows[1];

        var (view, window) = ShowPanel(panel);
        var handler = view.DragDropHandler;
        handler.BeginActiveDrag([ivanov]);

        var secondArchivedBorder = AttemptBorder(window, secondArchivedRow);
        Assert.That(
            handler.TryResolveDropTarget(secondArchivedBorder, out var borderTarget), Is.True);
        Assert.That(borderTarget.IsAllowed, Is.True);
        Assert.That(borderTarget.TargetRunId, Is.EqualTo(archivedRun.Id));
        Assert.That(borderTarget.HighlightGroup, Is.True);
        Assert.That(borderTarget.Subtitle, Is.EqualTo("В группу «5 «А»»"));

        var innerChild = secondArchivedBorder.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == secondArchivedRow.FullName);
        Assert.That(handler.TryResolveDropTarget(innerChild, out var innerTarget), Is.True);
        Assert.That(innerTarget.IsAllowed, Is.True);
        Assert.That(innerTarget.TargetRunId, Is.EqualTo(archivedRun.Id));
        Assert.That(innerTarget.HighlightGroup, Is.True);
        Assert.That(innerTarget.Subtitle, Is.EqualTo("В группу «5 «А»»"));

        Assert.That(handler.UpdateDragOverPreview(innerChild, PreviewPoint),
            Is.EqualTo(DragDropEffects.Move));
        AssertGroupHighlighted(window, archivedRun.Id, archivedRows);
        AssertGroupNotHighlighted(window, activeRun.Id, RowsOf(panel, activeRun.Id));
        AssertGroupNotHighlighted(window, thirdRun.Id, RowsOf(panel, thirdRun.Id));

        // Hovering the group divider keeps the whole group highlighted.
        var divider = DividerFor(window, archivedRun.Id);
        Assert.That(handler.UpdateDragOverPreview(divider, PreviewPoint),
            Is.EqualTo(DragDropEffects.Move));
        AssertGroupHighlighted(window, archivedRun.Id, archivedRows);

        await handler.DropOnTargetAsync(innerTarget);
        Assert.That(runStub.MoveBatchCalls, Has.Count.EqualTo(1));
        Assert.That(runStub.MoveBatchCalls[0].AttemptIds, Is.EqualTo(new[] { ivanov.Id }));
        Assert.That(runStub.MoveBatchCalls[0].TargetRunId, Is.EqualTo(archivedRun.Id));
        AssertNoDropTargetClasses(window);
    }

    [AvaloniaTest]
    public void DragOverGroup_NoDeadZoneBetweenDividerAndRows()
    {
        using var host = new EditorTestHost();
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out _, out var archivedRun, out _);
        var ivanov = panel.Attempts.Single(row => row.FullName == "Иванов Иван");
        var archivedRows = RowsOf(panel, archivedRun.Id);

        var (view, window) = ShowPanel(panel);
        var handler = view.DragDropHandler;
        handler.BeginActiveDrag([ivanov]);
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();

        var dropHost = view.FindControl<Border>("DropHost")
            ?? throw new AssertionException("DropHost should exist.");
        var divider = DividerFor(window, archivedRun.Id);
        var firstRow = AttemptBorder(window, archivedRows[0]);
        var lastRow = AttemptBorder(window, archivedRows[^1]);

        var dividerOrigin = divider.TranslatePoint(default, dropHost)
            ?? throw new AssertionException("Could not translate divider.");
        var firstRowOrigin = firstRow.TranslatePoint(default, dropHost)
            ?? throw new AssertionException("Could not translate first row.");
        var lastRowOrigin = lastRow.TranslatePoint(default, dropHost)
            ?? throw new AssertionException("Could not translate last row.");

        var dividerBottom = dividerOrigin.Y + divider.Bounds.Height;
        var lastRowBottom = lastRowOrigin.Y + lastRow.Bounds.Height;
        var sampleX = firstRowOrigin.X + 80;

        Assert.That(firstRowOrigin.Y - dividerBottom, Is.EqualTo(0).Within(0.01),
            "Divider and first row should meet with no dead margin gap.");

        for (var y = dividerOrigin.Y + 1; y <= lastRowBottom - 1; y += 0.5)
        {
            var hit = dropHost.InputHitTest(new Point(sampleX, y)) as Visual;
            Assert.That(hit, Is.Not.Null, $"Expected hit visual at y={y:0.0}.");
            Assert.That(handler.TryResolveDropTarget(hit!, out var target), Is.True,
                $"Expected drop target at y={y:0.0} (dividerBottom={dividerBottom:0.0}, firstRowTop={firstRowOrigin.Y:0.0}).");
            Assert.That(target.IsAllowed, Is.True, $"Expected allowed target at y={y:0.0}.");
            Assert.That(target.TargetRunId, Is.EqualTo(archivedRun.Id), $"Expected archived run at y={y:0.0}.");
            Assert.That(target.HighlightGroup, Is.True, $"Expected whole-group highlight at y={y:0.0}.");
        }

        handler.EndActiveDrag();
    }

    [AvaloniaTest]
    public void DragOverSameGroupRow_AndSingleGroupView_IgnoredWithoutHighlight()
    {
        using var host = new EditorTestHost();
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(
            host, out var activeRun, out var archivedRun, out _);
        var ivanov = panel.Attempts.Single(row => row.FullName == "Иванов Иван");
        var petrov = panel.Attempts.Single(row => row.FullName == "Петров Пётр");

        var (view, window) = ShowPanel(panel);
        var handler = view.DragDropHandler;
        handler.BeginActiveDrag([ivanov]);

        Assert.That(handler.TryResolveDropTarget(AttemptBorder(window, ivanov), out _), Is.False);
        var siblingBorder = AttemptBorder(window, petrov);
        Assert.That(handler.TryResolveDropTarget(siblingBorder, out _), Is.False);
        Assert.That(handler.UpdateDragOverPreview(siblingBorder, PreviewPoint),
            Is.EqualTo(DragDropEffects.None));
        AssertNoDropTargetClasses(window);

        // Single-group view never resolves student rows as drop targets.
        panel.RunsController.Select(activeRun.Id);
        panel.ApplyRowRunState();
        Dispatcher.UIThread.RunJobs();

        var archivedRow = RowsOf(panel, archivedRun.Id)[0];
        var otherBorder = AttemptBorder(window, archivedRow);
        Assert.That(handler.TryResolveDropTarget(otherBorder, out _), Is.False);
        Assert.That(handler.UpdateDragOverPreview(otherBorder, PreviewPoint),
            Is.EqualTo(DragDropEffects.None));
        AssertNoDropTargetClasses(window);
        handler.EndActiveDrag();
    }

    [AvaloniaTest]
    public void DragMixedGroupSelection_IgnoresDraggedRow_AllowsUnselectedRowInPartiallyMatchingGroup()
    {
        using var host = new EditorTestHost();
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out _, out var archivedRun, out _);
        var ivanov = panel.Attempts.Single(row => row.FullName == "Иванов Иван");
        var archivedRows = RowsOf(panel, archivedRun.Id);

        var (view, window) = ShowPanel(panel);
        var handler = view.DragDropHandler;
        handler.BeginActiveDrag([ivanov, archivedRows[0]]);

        Assert.That(
            handler.TryResolveDropTarget(AttemptBorder(window, archivedRows[0]), out _), Is.False);
        Assert.That(
            handler.TryResolveDropTarget(AttemptBorder(window, archivedRows[1]), out var target),
            Is.True);
        Assert.That(target.IsAllowed, Is.True);
        Assert.That(target.TargetRunId, Is.EqualTo(archivedRun.Id));
        Assert.That(target.HighlightGroup, Is.True);
        handler.EndActiveDrag();
    }

    [AvaloniaTest]
    public void DragSwitchTargetAndEndActiveDrag_ClearsPreviousGroupHighlights()
    {
        using var host = new EditorTestHost();
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(
            host, out var activeRun, out var archivedRun, out var thirdRun);
        var ivanov = panel.Attempts.Single(row => row.FullName == "Иванов Иван");

        var (view, window) = ShowPanel(panel);
        var handler = view.DragDropHandler;
        handler.BeginActiveDrag([ivanov]);

        var archivedRows = RowsOf(panel, archivedRun.Id);
        var archivedBorder = AttemptBorder(window, archivedRows[0]);
        Assert.That(handler.UpdateDragOverPreview(archivedBorder, PreviewPoint),
            Is.EqualTo(DragDropEffects.Move));
        AssertGroupHighlighted(window, archivedRun.Id, archivedRows);

        var thirdRows = RowsOf(panel, thirdRun.Id);
        var thirdBorder = AttemptBorder(window, thirdRows[0]);
        Assert.That(handler.UpdateDragOverPreview(thirdBorder, PreviewPoint),
            Is.EqualTo(DragDropEffects.Move));
        AssertGroupNotHighlighted(window, archivedRun.Id, archivedRows);
        AssertGroupHighlighted(window, thirdRun.Id, thirdRows);

        var chip = ChipBorder(window, archivedRun.Id);
        Assert.That(handler.UpdateDragOverPreview(chip, PreviewPoint),
            Is.EqualTo(DragDropEffects.Move));
        AssertGroupNotHighlighted(window, thirdRun.Id, thirdRows);
        AssertGroupNotHighlighted(window, activeRun.Id, RowsOf(panel, activeRun.Id));
        Assert.That(chip.Classes.Contains("drop-target"), Is.True,
            "Top-strip chip should be the only highlighted control.");
        Assert.That(ControlsWithClass(window, "drop-target").Count, Is.EqualTo(1));

        handler.EndActiveDrag();
        AssertNoDropTargetClasses(window);
    }

    [AvaloniaTest]
    public void DragOverGroupRow_RowReplacedMidDrag_RehighlightsNewRowOnNextPreview()
    {
        using var host = new EditorTestHost();
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out _, out var archivedRun, out _);
        var ivanov = panel.Attempts.Single(row => row.FullName == "Иванов Иван");
        var replacedRow = RowsOf(panel, archivedRun.Id)[1];

        var (view, window) = ShowPanel(panel);
        var handler = view.DragDropHandler;
        handler.BeginActiveDrag([ivanov]);
        var replacedBorder = AttemptBorder(window, replacedRow);
        Assert.That(handler.UpdateDragOverPreview(replacedBorder, PreviewPoint),
            Is.EqualTo(DragDropEffects.Move));
        AssertGroupHighlighted(window, archivedRun.Id, RowsOf(panel, archivedRun.Id));

        // Simulate a poll that swaps one row instance for a fresh one mid-drag
        // without changing the item count.
        var replacedIndex = panel.Attempts.IndexOf(replacedRow);
        panel.Attempts.RemoveAt(replacedIndex);
        var replacement = Row("Козлова Мария", archivedRun.Id, T0.AddMinutes(3));
        panel.Attempts.Insert(replacedIndex, replacement);
        panel.ApplyRowRunState();
        Dispatcher.UIThread.RunJobs();

        var replacementBorder = AttemptBorder(window, replacement);
        Assert.That(handler.UpdateDragOverPreview(replacementBorder, PreviewPoint),
            Is.EqualTo(DragDropEffects.Move));
        AssertGroupHighlighted(window, archivedRun.Id, RowsOf(panel, archivedRun.Id));
        handler.EndActiveDrag();
    }

    [AvaloniaTest]
    public void UpdateDragOverPreview_WithoutActiveDrag_ReturnsNoneWithoutThrowing()
    {
        using var host = new EditorTestHost();
        var runStub = new FakeQuizRunService();
        using var provider = BuildProvider(runStub, new FakeQuizAttemptService());
        host.Shell.AttachServicesForTests(provider);
        using var panel = CreatePanel(host, out _, out _, out _);

        var (view, window) = ShowPanel(panel);
        var border = AttemptBorder(window, panel.Attempts[0]);
        Assert.That(
            view.DragDropHandler.UpdateDragOverPreview(border, PreviewPoint),
            Is.EqualTo(DragDropEffects.None));
        AssertNoDropTargetClasses(window);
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
        activeRun = new QuizRunSummary(Guid.NewGuid(), quizId, "5 «Б»", T0, true, 2, 2, T0);
        archivedRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «А»", T0.AddDays(-1), false, 2, 2, T0);
        thirdRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «В»", T0.AddDays(-2), false, 1, 1, T0);
        var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        panel.RunsController.ApplyOverview(
            quizId, new QuizRunsOverview([activeRun, archivedRun, thirdRun], T0));
        panel.RunsController.Select(null);
        panel.Attempts.Add(Row("Иванов Иван", activeRun.Id, T0));
        panel.Attempts.Add(Row("Петров Пётр", activeRun.Id, T0.AddMinutes(1)));
        panel.Attempts.Add(Row("Сидоров Сидор", archivedRun.Id, T0.AddMinutes(2)));
        panel.Attempts.Add(Row("Козлова Мария", archivedRun.Id, T0.AddMinutes(3)));
        panel.Attempts.Add(Row("Волков Олег", thirdRun.Id, T0.AddMinutes(4)));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunState();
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

    private static List<QuizAttemptRowViewModel> RowsOf(
        QuizAttemptsPanelViewModel panel, Guid runId) =>
        panel.Attempts.Where(row => row.RunId == runId).ToList();

    private static Border AttemptBorder(Window window, QuizAttemptRowViewModel row) =>
        window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("attempt-item")
                && ReferenceEquals(border.DataContext, row));

    private static Border ChipBorder(Window window, Guid runId) =>
        window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("run-chip")
                && border.DataContext is QuizRunChipViewModel chip
                && chip.RunId == runId);

    private static Button DividerFor(Window window, Guid runId) =>
        window.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Classes.Contains("run-group-divider")
                && button.IsVisible
                && button.DataContext is QuizAttemptRowViewModel row
                && row.RunId == runId);

    private static List<Control> ControlsWithClass(Window window, string className) =>
        window.GetVisualDescendants().OfType<Control>()
            .Where(control => control.Classes.Contains(className))
            .ToList();

    private static void AssertGroupHighlighted(
        Window window,
        Guid runId,
        List<QuizAttemptRowViewModel> rows)
    {
        Assert.That(DividerFor(window, runId).Classes.Contains("drop-target"), Is.True,
            "Target group divider should be highlighted.");
        for (var i = 0; i < rows.Count; i++)
        {
            var border = AttemptBorder(window, rows[i]);
            Assert.That(border.Classes.Contains("drop-target"), Is.True,
                $"Row {rows[i].FullName} should be highlighted.");
            var isLast = i == rows.Count - 1;
            Assert.That(border.Classes.Contains("drop-target-last"), Is.EqualTo(isLast),
                $"Row {rows[i].FullName} drop-target-last should be {isLast}.");
        }
    }

    private static void AssertGroupNotHighlighted(
        Window window,
        Guid runId,
        List<QuizAttemptRowViewModel> rows)
    {
        Assert.That(DividerFor(window, runId).Classes.Contains("drop-target"), Is.False,
            "Non-target group divider must not be highlighted.");
        foreach (var row in rows)
        {
            var border = AttemptBorder(window, row);
            Assert.That(border.Classes.Contains("drop-target"), Is.False,
                $"Row {row.FullName} must not be highlighted.");
            Assert.That(border.Classes.Contains("drop-target-last"), Is.False,
                $"Row {row.FullName} must not be drop-target-last.");
        }
    }

    private static void AssertNoDropTargetClasses(Window window)
    {
        Assert.That(ControlsWithClass(window, "drop-target"), Is.Empty,
            "No control should keep .drop-target.");
        Assert.That(ControlsWithClass(window, "drop-target-last"), Is.Empty,
            "No control should keep .drop-target-last.");
    }

    private static QuizAttemptRowViewModel Row(
        string fullName, Guid runId, DateTimeOffset openedAt) =>
        new(new QuizAttemptSummary(
            Guid.NewGuid(),
            fullName,
            Domain.Attempts.QuizAttemptStatus.Submitted,
            openedAt,
            openedAt.AddMinutes(4),
            Correct: 3,
            Total: 5,
            RunId: runId));
}
