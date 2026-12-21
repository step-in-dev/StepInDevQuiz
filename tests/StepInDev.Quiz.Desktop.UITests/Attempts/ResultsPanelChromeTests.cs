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
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class ResultsPanelChromeTests
{
    private static readonly string[] AttemptRowMenuHeaders =
        ["Переименовать…", "Удалить…"];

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

        menu.Open(attemptBorder);
        Dispatcher.UIThread.RunJobs();
        var headers = menu.Items.OfType<MenuItem>().Select(item => item.Header?.ToString()).ToList();
        Assert.That(headers, Is.EqualTo(AttemptRowMenuHeaders));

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

    [AvaloniaTest]
    public void GroupChip_Click_SwitchesSelectionAndShowsArchivedBanner()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var t0 = new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
        var activeRun = new QuizRunSummary(Guid.NewGuid(), quizId, "5 «Б»", t0, true, 2, 0, t0);
        var archivedRun = new QuizRunSummary(Guid.NewGuid(), quizId, "5 «А»", t0.AddDays(-1), false, 1, 0, t0);
        panel.RunsController.ApplyOverview(quizId, new QuizRunsOverview([activeRun, archivedRun], t0));
        panel.ShowResultsChrome = true;
        panel.HasAttempts = true;

        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window { Width = 1100, Height = 560, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var archivedChip = ChipButton(window, archivedRun.Id);
        Click(window, archivedChip, Center(archivedChip));
        Assert.That(panel.RunsController.SelectedRunId, Is.EqualTo(archivedRun.Id));

        var strip = window.GetVisualDescendants().OfType<QuizRunsStripView>().Single();
        var banner = strip.FindControl<Border>("ArchivedRunBanner")
            ?? throw new AssertionException("ArchivedRunBanner should exist");
        Assert.That(banner.IsVisible, Is.True);
        Assert.That(panel.RunsController.ArchivedBannerText, Does.Contain("«5 «Б»»"));

        var backToCurrent = window.GetVisualDescendants().OfType<Button>()
            .First(button => button.Content?.ToString() == "К текущей");
        Click(window, backToCurrent, Center(backToCurrent));
        Assert.That(panel.RunsController.SelectedRunId, Is.EqualTo(activeRun.Id));
        Assert.That(banner.IsVisible, Is.False);
    }

    [AvaloniaTest]
    public void NewRunFlyout_Enter_CreatesGroupWithTypedName()
    {
        using var host = new EditorTestHost();
        var stub = new FakeQuizRunService();
        var provider = new ServiceCollection()
            .AddScoped<IQuizRunService>(_ => stub)
            .AddScoped<IQuizAttemptService>(_ => new FakeQuizAttemptService())
            .AddSingleton<IUiPreferencesStore>(_ => new FakeUiPreferencesStore())
            .BuildServiceProvider();
        host.Shell.AttachServicesForTests(provider);
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => host.Editor);
        panel.NotifySelectedEditorChanged();
        Dispatcher.UIThread.RunJobs();
        panel.ShowResultsChrome = true;

        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window { Width = 1100, Height = 520, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var newButton = window.GetVisualDescendants().OfType<Button>()
            .First(button => button.Name == "NewRunButton");
        var flyout = newButton.Flyout as Flyout
            ?? throw new AssertionException("NewRunButton should use Flyout");
        flyout.ShowAt(newButton);
        Dispatcher.UIThread.RunJobs();

        var box = window.GetVisualDescendants().OfType<TextBox>().Single();
        box.Text = "8А";
        box.Focus();
        Dispatcher.UIThread.RunJobs();
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.That(stub.StartNewCalls, Has.Some.EqualTo((host.Seed.Id, (string?)"8А")));
        Assert.That(flyout.IsOpen, Is.False);
        provider.Dispose();
    }

    [AvaloniaTest]
    public void Strip_WideWindow_NewGroupButtonComesFirstBeforeChips()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var t0 = new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
        var activeRun = new QuizRunSummary(Guid.NewGuid(), quizId, "5 «Б»", t0, true, 4, 0, t0);
        var archivedRun = new QuizRunSummary(Guid.NewGuid(), quizId, "5 «А»", t0.AddDays(-1), false, 3, 0, t0);
        panel.RunsController.ApplyOverview(quizId, new QuizRunsOverview([activeRun, archivedRun], t0));
        panel.ShowResultsChrome = true;
        panel.HasAttempts = true;

        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window { Width = 1100, Height = 520, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var strip = window.GetVisualDescendants().OfType<QuizRunsStripView>().Single();
        Assert.That(strip.GetVisualDescendants().OfType<ScrollViewer>(), Is.Empty,
            "Group strip should wrap instead of scrolling horizontally");

        var newButton = strip.FindControl<Button>("NewRunButton")
            ?? throw new AssertionException("NewRunButton should exist");
        var firstChip = strip.GetVisualDescendants().OfType<Border>()
            .First(border => border.Classes.Contains("run-chip") && border.DataContext is QuizRunChipViewModel);
        var lastChip = strip.GetVisualDescendants().OfType<Border>()
            .Last(border => border.Classes.Contains("run-chip") && border.DataContext is QuizRunChipViewModel);
        var allChip = strip.FindControl<Border>("AllRunsChip")
            ?? throw new AssertionException("AllRunsChip should exist");

        var newTopLeft = newButton.TranslatePoint(default, window)
            ?? throw new AssertionException("NewRunButton should map onto the window");
        var firstChipTopLeft = firstChip.TranslatePoint(default, window)
            ?? throw new AssertionException("First chip should map onto the window");
        var lastChipTopLeft = lastChip.TranslatePoint(default, window)
            ?? throw new AssertionException("Last chip should map onto the window");
        var allChipTopLeft = allChip.TranslatePoint(default, window)
            ?? throw new AssertionException("AllRunsChip should map onto the window");

        Assert.That(newTopLeft.X + newButton.Bounds.Width, Is.LessThan(firstChipTopLeft.X),
            "«Новая группа» should appear to the left of the first group chip");
        Assert.That(firstChipTopLeft.Y, Is.EqualTo(newTopLeft.Y).Within(1.0),
            "Wide window should keep «Новая группа» and chips on the same row");
        Assert.That(allChipTopLeft.X - (lastChipTopLeft.X + lastChip.Bounds.Width), Is.EqualTo(6.0).Within(1.0),
            "Hidden overflow button should not leave an extra horizontal gap before «Все»");
    }

    [AvaloniaTest]
    public void Strip_NarrowWindow_WrapsGroupsAcrossRowsWithoutScrollBar()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var t0 = new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
        var runs = new[]
        {
            new QuizRunSummary(Guid.NewGuid(), quizId, "5 «Б»", t0, true, 4, 0, t0),
            new QuizRunSummary(Guid.NewGuid(), quizId, "8А (1 подгруппа)", t0.AddDays(-1), false, 12, 0, t0),
            new QuizRunSummary(Guid.NewGuid(), quizId, "8А (2 подгруппа)", t0.AddDays(-2), false, 9, 0, t0),
            new QuizRunSummary(Guid.NewGuid(), quizId, "8Б (1 подгруппа)", t0.AddDays(-3), false, 7, 0, t0),
        };
        panel.RunsController.ApplyOverview(quizId, new QuizRunsOverview(runs, t0));
        panel.ShowResultsChrome = true;
        panel.HasAttempts = true;

        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window { Width = 480, Height = 520, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var strip = window.GetVisualDescendants().OfType<QuizRunsStripView>().Single();
        Assert.That(strip.GetVisualDescendants().OfType<ScrollViewer>(), Is.Empty);

        var wrapPanel = strip.FindControl<WrapPanel>("RunChipsPanel")
            ?? throw new AssertionException("RunChipsPanel should exist");
        var visiblePills = wrapPanel.Children.Where(control => control.IsVisible).ToList();
        Assert.That(visiblePills, Has.Count.EqualTo(6)); // NewRunButton + 4 chips + AllRunsChip

        var positions = visiblePills
            .Select(control => (
                Control: control,
                Origin: control.TranslatePoint(default, window)
                    ?? throw new AssertionException($"{control.Name ?? control.GetType().Name} should map onto window")))
            .ToList();

        Assert.That(positions[0].Control.Name, Is.EqualTo("NewRunButton"));
        var distinctRows = positions.Select(item => Math.Round(item.Origin.Y)).Distinct().ToList();
        Assert.That(distinctRows.Count, Is.GreaterThanOrEqualTo(2),
            "Group pills should wrap onto multiple rows in a narrow window");
        Assert.That(positions[1].Origin.Y, Is.EqualTo(positions[0].Origin.Y).Within(1.0),
            "First group chip should share row 1 with «Новая группа» instead of wrapping the whole chip block");

        foreach (var (control, origin) in positions)
        {
            Assert.That(origin.X, Is.GreaterThanOrEqualTo(0));
            Assert.That(origin.X + control.Bounds.Width, Is.LessThanOrEqualTo(window.Bounds.Width),
                $"Pill {control.Name ?? control.GetType().Name} should stay inside the narrow window");
        }
    }

    [AvaloniaTest]
    public void AttemptRow_ViewableAndNonViewableRows_ShareUniformCompactHeightAndAlignedNames()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        panel.ShowResultsChrome = true;
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;

        var stamp = QuizContentFixtures.CreatedAt.AddMinutes(2);
        var viewableRow = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Иванов Иван",
            Domain.Attempts.QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            stamp,
            Correct: 3,
            Total: 4,
            ProgressUpdatedAt: stamp));
        var progressRow = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Петрова Анна",
            Domain.Attempts.QuizAttemptStatus.Opened,
            QuizContentFixtures.CreatedAt,
            SubmittedAt: null,
            Correct: 1,
            Total: 4,
            CurrentQuestion: 2,
            QuestionCount: 4,
            ProgressUpdatedAt: stamp));
        var legacyRow = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Legacy без прогресса",
            Domain.Attempts.QuizAttemptStatus.Opened,
            stamp,
            SubmittedAt: null,
            Correct: null,
            Total: null));
        Assert.That(viewableRow.CanViewAnswers, Is.True);
        Assert.That(progressRow.CanViewAnswers, Is.True);
        Assert.That(progressRow.HasQuestionProgress, Is.True);
        Assert.That(legacyRow.CanViewAnswers, Is.False);
        panel.Attempts.Add(viewableRow);
        panel.Attempts.Add(progressRow);
        panel.Attempts.Add(legacyRow);

        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window { Width = 1100, Height = 520, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var headerCheckBox = window.GetVisualDescendants()
            .OfType<CheckBox>()
            .Single(checkBox => checkBox.Classes.Contains("attempt-select-header"));
        var rowCheckBoxes = window.GetVisualDescendants()
            .OfType<CheckBox>()
            .Where(checkBox => checkBox.Classes.Contains("attempt-select-box"))
            .ToList();
        Assert.That(rowCheckBoxes, Has.Count.EqualTo(3));
        Assert.That(headerCheckBox.Bounds.Height, Is.LessThanOrEqualTo(20.5));
        foreach (var checkBox in rowCheckBoxes)
        {
            Assert.That(checkBox.Bounds.Height, Is.LessThanOrEqualTo(20.5));
        }

        var attemptBorders = window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("attempt-item"))
            .ToList();
        Assert.That(attemptBorders, Has.Count.EqualTo(3));
        foreach (var border in attemptBorders)
        {
            Assert.That(border.Bounds.Height, Is.EqualTo(41.0).Within(1.0),
                "All attempt rows should share the compact 41px height");
        }

        Assert.That(attemptBorders[0].Bounds.Height,
            Is.EqualTo(attemptBorders[1].Bounds.Height).Within(0.5));
        Assert.That(attemptBorders[0].Bounds.Height,
            Is.EqualTo(attemptBorders[2].Bounds.Height).Within(0.5));

        var eyeButtons = attemptBorders
            .Select(border => border.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => ToolTip.GetTip(button)?.ToString() == "Ответы"))
            .ToList();
        foreach (var eyeButton in eyeButtons.Take(2))
        {
            Assert.That(eyeButton.IsVisible, Is.True);
            Assert.That(eyeButton.Bounds.Width, Is.EqualTo(20.0).Within(0.5));
            Assert.That(eyeButton.Bounds.Height, Is.EqualTo(20.0).Within(0.5));
        }

        Assert.That(eyeButtons[2].IsVisible, Is.False);

        var nameOriginsX = attemptBorders
            .Select(border => border.GetVisualDescendants()
                .OfType<TextBlock>()
                .First(tb => tb.Text is "Иванов Иван" or "Петрова Анна" or "Legacy без прогресса")
                .TranslatePoint(default, window)!.Value.X)
            .ToList();
        Assert.That(nameOriginsX[1], Is.EqualTo(nameOriginsX[0]).Within(0.5));
        Assert.That(nameOriginsX[2], Is.EqualTo(nameOriginsX[0]).Within(0.5));

        Click(window, rowCheckBoxes[0], Center(rowCheckBoxes[0]));
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(1));

        Click(window, headerCheckBox, Center(headerCheckBox));
        Assert.That(panel.Selection.SelectedCount, Is.EqualTo(3));
    }

    private static Point Center(Visual visual) =>
        new(Math.Max(visual.Bounds.Width / 2, 4), Math.Max(visual.Bounds.Height / 2, 4));

    private static Button ChipButton(Window window, Guid runId) =>
        window.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(button =>
                button.Classes.Contains("run-chip-main")
                && button.DataContext is QuizRunChipViewModel chip
                && chip.RunId == runId)
        ?? throw new AssertionException($"Group chip for run {runId} should be present");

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
