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

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class ResultsPanelChromeTests
{
    private static readonly string[] AttemptRowMenuHeaders =
        ["Переименовать…", "Перенести в проведение", "Отделить с этой попытки в новое проведение…", "Удалить…"];

    [AvaloniaTest]
    public void AnalyticsRow_Tap_InvokesDiscussCommand()
    {
        Guid? discussed = null;
        var questionId = Guid.NewGuid();
        var viewModel = new QuizErrorAnalysisViewModel(id => discussed = id);
        viewModel.ApplyReport(Report(questionId, "Сколько будет 2 + 2?"));

        var view = new QuizErrorAnalysisView { DataContext = viewModel };
        var window = new Window
        {
            Width = 800,
            Height = 400,
            Content = view,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var row = window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("analytics-row"));
        Click(window, row, new Point(row.Bounds.Width / 2, row.Bounds.Height / 2));

        Assert.That(discussed, Is.EqualTo(questionId));
    }

    [AvaloniaTest]
    public void Header_SortFlyoutAndOverflowMenu_AreWired()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        panel.ShowResultsChrome = true;
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowErrorAnalysis = true;
        panel.ErrorAnalysis.ApplyReport(Report(Guid.NewGuid(), "Вопрос"));

        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window
        {
            Width = 1100,
            Height = 520,
            Content = view,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var sortBadge = view.FindControl<Button>("SortOrderBadge")
            ?? throw new AssertionException("SortOrderBadge should be present");
        var sortFlyout = sortBadge.Flyout as MenuFlyout
            ?? throw new AssertionException("SortOrderBadge should use MenuFlyout");
        var sortHeaders = sortFlyout.Items.OfType<MenuItem>().Select(item => item.Header?.ToString()).ToList();
        Assert.That(sortHeaders, Has.Count.EqualTo(2));
        Assert.That(sortHeaders[0], Is.EqualTo("По порядку"));
        Assert.That(sortHeaders[1], Is.EqualTo("Сначала сложные"));

        sortFlyout.ShowAt(sortBadge);
        Dispatcher.UIThread.RunJobs();
        var hardest = OpenMenuItem(window, "Сначала сложные");
        Assert.That(hardest.Command, Is.SameAs(panel.ErrorAnalysis.SortByHardestCommand));
        Click(window, hardest, new Point(Math.Max(hardest.Bounds.Width / 2, 8), Math.Max(hardest.Bounds.Height / 2, 8)));
        Assert.That(panel.ErrorAnalysis.SortHardestFirst, Is.True);
        Assert.That(panel.ErrorAnalysis.SortOrderText, Is.EqualTo("Сначала сложные"));
        sortFlyout.Hide();
        Dispatcher.UIThread.RunJobs();

        var overflow = view.FindControl<Button>("ResultsOverflowButton")
            ?? throw new AssertionException("ResultsOverflowButton should be present");
        Assert.That(overflow.IsVisible, Is.True);
        var overflowFlyout = overflow.Flyout as MenuFlyout
            ?? throw new AssertionException("ResultsOverflowButton should use MenuFlyout");
        overflowFlyout.ShowAt(overflow);
        Dispatcher.UIThread.RunJobs();
        Assert.That(
            overflowFlyout.Items.OfType<MenuItem>()
                .Where(item => item.IsVisible)
                .Select(item => item.Header?.ToString())
                .Single(),
            Is.EqualTo("Очистить результаты…"));
        var clear = OpenMenuItem(window, "Очистить результаты…");
        Assert.That(clear.Command, Is.SameAs(panel.ClearAttemptsCommand));
        overflowFlyout.Hide();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaTest]
    public void AttemptRow_ContextMenu_WiresRenameAndDeleteCommands()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        panel.ShowResultsChrome = true;
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;

        var stamp = QuizContentFixtures.CreatedAt.AddMinutes(2);
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Иванов Иван",
            Domain.Attempts.QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            stamp,
            Correct: 3,
            Total: 4,
            ProgressUpdatedAt: stamp));
        panel.Attempts.Add(row);

        var openAnswersCalled = false;
        panel.ShowAnswers = _ => openAnswersCalled = true;

        var renamePromptCalled = false;
        panel.PromptTextAsync = (_, _, _, _, _) =>
        {
            renamePromptCalled = true;
            return Task.FromResult<string?>(null);
        };

        var deleteConfirmCalled = false;
        panel.ConfirmAsync = (_, _) =>
        {
            deleteConfirmCalled = true;
            return Task.FromResult(false);
        };

        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window
        {
            Width = 1100,
            Height = 520,
            Content = view,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var attemptBorder = window.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("attempt-item"));

        var inlineDeleteButtons = attemptBorder.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => ReferenceEquals(button.Command, panel.DeleteAttemptCommand))
            .ToList();
        Assert.That(inlineDeleteButtons, Is.Empty);

        var menu = attemptBorder.ContextMenu
            ?? throw new AssertionException("Attempt row should have a ContextMenu");
        var headers = menu.Items.OfType<MenuItem>().Select(item => item.Header?.ToString()).ToList();
        Assert.That(headers, Is.EqualTo(AttemptRowMenuHeaders));

        menu.Open(attemptBorder);
        Dispatcher.UIThread.RunJobs();

        var renameItem = OpenMenuItem(window, "Переименовать…");
        Assert.That(renameItem.Command, Is.SameAs(panel.RenameAttemptCommand));
        Assert.That(renameItem.CommandParameter, Is.SameAs(row));
        Click(window, renameItem, new Point(Math.Max(renameItem.Bounds.Width / 2, 8), Math.Max(renameItem.Bounds.Height / 2, 8)));
        Assert.That(renamePromptCalled, Is.True);

        menu.Open(attemptBorder);
        Dispatcher.UIThread.RunJobs();

        var deleteItem = OpenMenuItem(window, "Удалить…");
        Assert.That(deleteItem.Command, Is.SameAs(panel.DeleteAttemptCommand));
        Assert.That(deleteItem.CommandParameter, Is.SameAs(row));
        Click(window, deleteItem, new Point(Math.Max(deleteItem.Bounds.Width / 2, 8), Math.Max(deleteItem.Bounds.Height / 2, 8)));
        Assert.That(deleteConfirmCalled, Is.True);

        // Right-clicking the name cell opens the row menu but must not open answers.
        menu.Close();
        Dispatcher.UIThread.RunJobs();
        var nameCell = attemptBorder.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Classes.Contains("attempt-row"));
        var point = nameCell.TranslatePoint(new Point(nameCell.Bounds.Width / 2, nameCell.Bounds.Height / 2), window)
            ?? throw new AssertionException("Could not translate name cell point");
        window.MouseDown(point, MouseButton.Right);
        window.MouseUp(point, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.That(menu.IsOpen, Is.True, "Right-clicking a row should open its context menu");
        Assert.That(openAnswersCalled, Is.False);
        menu.Close();
    }

    private static QuizAnalyticsReport Report(Guid questionId, string prompt) =>
        new(
            Guid.NewGuid(),
            "Арифметика",
            4,
            DateTimeOffset.UtcNow,
            [
                new QuestionAnalytics(
                    questionId,
                    1,
                    prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    4,
                    4,
                    1,
                    3,
                    0,
                    25,
                    Choices:
                    [
                        new ChoiceFrequency(Guid.NewGuid(), "4", true, 1, 25),
                        new ChoiceFrequency(Guid.NewGuid(), "5", false, 3, 75)
                    ])
            ]);

    private static MenuItem OpenMenuItem(Window window, string header) =>
        window.GetVisualDescendants()
            .OfType<MenuItem>()
            .FirstOrDefault(item => item.Header?.ToString() == header)
        ?? throw new AssertionException($"Menu item «{header}» should be in the open flyout.");

    private static void Click(Window window, Visual target, Point clickInTarget)
    {
        var clickInWindow = target.TranslatePoint(clickInTarget, window)
            ?? throw new AssertionException("Click point should map onto the window.");
        window.MouseMove(clickInWindow);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
