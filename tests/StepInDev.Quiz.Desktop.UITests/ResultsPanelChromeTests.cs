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
        ["Переименовать…", "Перенести в группу…", "Отделить в новую группу…", "Удалить…"];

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

        // Bound headers (split label) resolve when the menu opens and inherits DataContext.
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
        var stub = new StubQuizRunService();
        var provider = new ServiceCollection()
            .AddScoped<IQuizRunService>(_ => stub)
            .AddScoped<IQuizAttemptService>(_ => new StubQuizAttemptService())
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
    public void SplitGapBanner_DismissButton_HidesBanner()
    {
        using var host = new EditorTestHost();
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var t0 = new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);
        var activeRun = new QuizRunSummary(Guid.NewGuid(), quizId, "5 «Б»", t0, true, 3, 0, t0);
        panel.RunsController.ApplyOverview(quizId, new QuizRunsOverview([activeRun], t0));
        panel.Attempts.Add(Row("Иванов Иван", activeRun.Id, t0));
        panel.Attempts.Add(Row("Петрова Анна", activeRun.Id, t0.AddMinutes(30)));
        panel.Attempts.Add(Row("Сидоров Пётр", activeRun.Id, t0.AddMinutes(35)));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunActions();
        Assert.That(panel.ShowSplitGapHint, Is.True);

        var view = new QuizAttemptsPanelView { DataContext = panel };
        var window = new Window { Width = 1100, Height = 560, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var strip = window.GetVisualDescendants().OfType<QuizRunsStripView>().Single();
        var banner = strip.FindControl<Border>("SplitGapBanner")
            ?? throw new AssertionException("SplitGapBanner should exist");
        Assert.That(banner.IsVisible, Is.True);

        var dismiss = banner.GetVisualDescendants().OfType<Button>()
            .First(button => ToolTip.GetTip(button)?.ToString() == "Не показывать");
        Click(window, dismiss, Center(dismiss));

        Assert.That(panel.ShowSplitGapHint, Is.False);
        Assert.That(banner.IsVisible, Is.False);
    }

    [AvaloniaTest]
    public void Strip_NarrowWindow_NewGroupButtonReachableViaScroll()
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
        var scroller = strip.FindControl<ScrollViewer>("RunStripScroller")
            ?? throw new AssertionException("RunStripScroller should exist");
        var maxOffsetX = Math.Max(0, scroller.Extent.Width - scroller.Viewport.Width);
        Assert.That(maxOffsetX, Is.GreaterThan(0), "Strip content should overflow a narrow window");

        scroller.Offset = new Vector(maxOffsetX, 0);
        Dispatcher.UIThread.RunJobs();

        var newButton = strip.GetVisualDescendants().OfType<Button>()
            .First(button => button.Name == "NewRunButton");
        var centerInWindow = newButton.TranslatePoint(Center(newButton), window)
            ?? throw new AssertionException("NewRunButton should map onto the window");
        Assert.That(centerInWindow.X, Is.InRange(0, window.Bounds.Width));
        Assert.That(centerInWindow.Y, Is.InRange(0, window.Bounds.Height));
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

    private sealed class StubQuizRunService : IQuizRunService
    {
        public List<(Guid QuizId, string? Name)> StartNewCalls { get; } = [];

        public Task<QuizRunsOverview> ListByQuizId(
            Guid quizId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new QuizRunsOverview([], null));

        public Task<QuizRunSummary> StartNewRun(
            Guid quizId,
            string? name,
            CancellationToken cancellationToken = default)
        {
            StartNewCalls.Add((quizId, name));
            return Task.FromResult(new QuizRunSummary(
                Guid.NewGuid(), quizId, name ?? string.Empty,
                DateTimeOffset.UtcNow, true, 0, 0, null));
        }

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

        public List<(IReadOnlyList<Guid> AttemptIds, Guid TargetRunId)> MoveBatchCalls { get; } = [];

        public List<(IReadOnlyList<Guid> AttemptIds, string? Name)> MoveToNewRunCalls { get; } = [];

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

        public Task RenameAttempt(
            Guid attemptId,
            string fullName,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public List<IReadOnlyList<Guid>> DeleteBatchCalls { get; } = [];

        public Task<int> DeleteAttempts(
            IReadOnlyList<Guid> attemptIds,
            CancellationToken cancellationToken = default)
        {
            DeleteBatchCalls.Add(attemptIds.ToList());
            return Task.FromResult(attemptIds.Distinct().Count());
        }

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
