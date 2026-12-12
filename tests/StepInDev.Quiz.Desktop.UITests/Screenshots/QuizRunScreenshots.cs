using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

/// <summary>
/// Visual evidence for the «Проведения» run selector in the Results panel.
/// Run with <c>STEPINDEV_SCREENSHOT_DIR</c> set to get PNGs.
/// </summary>
[TestFixture]
public sealed class QuizRunScreenshots
{
    [AvaloniaTest]
    public void Results_RunSelectorAllRuns()
    {
        using var host = new EditorTestHost();
        // Standalone panel with no selected quiz so poll sync does not wipe seeded rows.
        using var panel = new QuizAttemptsPanelViewModel(host.Shell, () => null);
        var quizId = Guid.NewGuid();
        var firstRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «А» (1 гр.)",
            new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero), false, 12, 11,
            new DateTimeOffset(2026, 12, 10, 9, 40, 0, TimeSpan.Zero));
        var secondRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «А» (2 гр.)",
            new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero), false, 3, 3,
            new DateTimeOffset(2026, 12, 11, 9, 35, 0, TimeSpan.Zero));
        var activeRun = new QuizRunSummary(
            Guid.NewGuid(), quizId, "5 «Б»",
            new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.Zero), true, 4, 2,
            new DateTimeOffset(2026, 12, 12, 9, 31, 0, TimeSpan.Zero));
        panel.RunsController.ApplyOverview(
            quizId,
            new QuizRunsOverview(
                [firstRun, secondRun, activeRun],
                new DateTimeOffset(2026, 12, 12, 9, 40, 0, TimeSpan.Zero)));
        panel.RunsController.Select(null);

        var openedAt = new DateTimeOffset(2026, 12, 12, 9, 2, 0, TimeSpan.Zero);
        panel.Attempts.Add(Row("Иванов Иван", activeRun.Id, openedAt, submitted: true));
        panel.Attempts.Add(Row("Петрова Анна", firstRun.Id, openedAt.AddMinutes(-1440), submitted: true));
        panel.Attempts.Add(Row("Сидоров Пётр", activeRun.Id, openedAt.AddMinutes(10)));
        panel.Attempts.Add(Row("Козлова Мария", secondRun.Id, openedAt.AddMinutes(-2880), submitted: true));
        panel.HasAttempts = true;
        panel.HasSubmittedAttempts = true;
        panel.ShowResultsChrome = true;
        panel.ApplyRowRunActions();

        var window = new Window
        {
            Width = 1100,
            Height = 520,
            Content = new QuizAttemptsPanelView { DataContext = panel },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "results-runs-selector"));
    }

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
