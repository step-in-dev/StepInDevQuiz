using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class TypingAttemptsPanelUiTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);

    [AvaloniaTest]
    public async Task TypingAttemptsPanel_SelectRangeEscAndDragMoveOntoChip_Work()
    {
        using var host = new EditorTestHost();
        var details = SeedControlTextWithAttempts(host, out var run2Id);
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(details.Id));

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.SelectResultsTabCommand.Execute(null);
        await WaitFor(() => workspace.AttemptsPanel.Attempts.Count == 3);

        var panel = workspace.AttemptsPanel;
        var view = new TypingAttemptsPanelView { DataContext = panel };
        var window = new Window { Width = 1100, Height = 640, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(view.FindControl<Button>("ResultsOverflowButton"), Is.Not.Null);

        panel.ToggleRowSelection(panel.Attempts[0], isShiftHeld: false);
        Assert.That(panel.ShowSelectionBar, Is.True);
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(1));

        panel.ToggleRowSelection(panel.Attempts[2], isShiftHeld: true);
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(3));

        view.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.Escape,
        });
        Dispatcher.UIThread.RunJobs();
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(0));
        Assert.That(panel.ShowSelectionBar, Is.False);

        var targetRow = panel.Attempts[0];
        var targetChip = view.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("run-chip")
                && border.DataContext is QuizRunChipViewModel chip
                && chip.RunId == run2Id);
        var handler = view.DragDropHandler;
        handler.BeginActiveDrag([targetRow]);
        Assert.That(handler.TryResolveDropTarget(targetChip, out var dropTarget), Is.True);
        Assert.That(dropTarget.IsAllowed, Is.True);
        Assert.That(dropTarget.TargetRunId, Is.EqualTo(run2Id));
        await handler.DropOnTargetAsync(dropTarget);

        Assert.That(host.TypingAttempts.Items.Single(item => item.Id == targetRow.Id).RunId, Is.EqualTo(run2Id));
        window.Close();
    }

    [AvaloniaTest]
    public async Task TypingTextEditorView_BuiltInHidesModeBadgesAndCustomShowsThem()
    {
        using var host = new EditorTestHost();
        var details = SeedControlTextWithAttempts(host, out _);
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectBuiltInNodeAsync(workspace.FindBuiltInNode("be-warmup-01")!);

        var view = new TypingTextEditorView { DataContext = workspace.SelectedRightPane };
        var window = new Window { Width = 1100, Height = 720, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var modeBadge = view.FindControl<Button>("ModeBadge");
        var hintsBadge = view.FindControl<Button>("HintsBadge");
        Assert.That(modeBadge, Is.Not.Null);
        Assert.That(hintsBadge, Is.Not.Null);
        Assert.That(modeBadge!.IsEffectivelyVisible, Is.False);
        Assert.That(hintsBadge!.IsEffectivelyVisible, Is.False);

        await workspace.SelectNodeAsync(workspace.FindCustomNode(details.Id));
        view.DataContext = workspace.SelectedRightPane;
        Dispatcher.UIThread.RunJobs();

        Assert.That(modeBadge.IsEffectivelyVisible, Is.True);
        Assert.That(hintsBadge.IsEffectivelyVisible, Is.True);
        window.Close();
    }

    private static TypingTextDetails SeedControlTextWithAttempts(EditorTestHost host, out Guid run2Id)
    {
        var details = new TypingTextDetails(
            Guid.NewGuid(), "Контроль скорости", TypingLanguage.Ru, "Кот сидит на окне.",
            "CTRL09", null, T0, T0, TypingMode.Control, AllowHints: false);
        host.TypingTexts.Seed(details);
        var run1Id = Guid.NewGuid();
        run2Id = Guid.NewGuid();
        host.TypingRuns.Runs.Add(new TypingRunSummary(run1Id, details.Id, "8А", T0, IsActive: true, 0, null));
        host.TypingRuns.Runs.Add(new TypingRunSummary(run2Id, details.Id, "8Б", T0.AddDays(-1), IsActive: false, 0, null));
        host.TypingAttempts.Items.Add(new TypingAttemptSummary(
            Guid.NewGuid(), "Иванов Иван", QuizAttemptStatus.Submitted,
            T0.AddMinutes(-3), T0, null, 18, 18, 10_000, 0, 108, 100.0, null, "10.0.0.1", null, run1Id));
        host.TypingAttempts.Items.Add(new TypingAttemptSummary(
            Guid.NewGuid(), "Петров Пётр", QuizAttemptStatus.Submitted,
            T0.AddMinutes(-2), T0, null, 18, 18, 12_000, 1, 90, 95.0, "о", "10.0.0.2", null, run1Id));
        host.TypingAttempts.Items.Add(new TypingAttemptSummary(
            Guid.NewGuid(), "Сидоров Сидор", QuizAttemptStatus.Opened,
            T0.AddMinutes(-1), null, T0, 9, 18, null, null, null, null, null, "10.0.0.3", null, run1Id));
        return details;
    }

    private static async Task WaitFor(Func<bool> predicate, int timeoutMs = 2000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!predicate() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(15);
        }

        Assert.That(predicate(), Is.True, "Timed out waiting for condition.");
    }
}
