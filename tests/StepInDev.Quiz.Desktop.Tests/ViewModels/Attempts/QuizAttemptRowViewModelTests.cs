using System.Globalization;
using Avalonia.Controls;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptRowViewModelTests
{
    [TestCase(0, 12, "0 из 12", "0%")]
    [TestCase(9, 12, "9 из 12", "75%")]
    [TestCase(1, 3, "1 из 3", "33%")]
    [TestCase(2, 3, "2 из 3", "67%")]
    [TestCase(5, 6, "5 из 6", "83%")] // weighted points: e.g. only a 5-point item correct of 1+5
    public void ScoreAndPercentage_FormatSubmittedAttempt(
        int correct,
        int total,
        string expectedScore,
        string expectedPercentage)
    {
        var row = CreateSubmittedRow(correct, total);

        Assert.That(row.ScoreText, Is.EqualTo(expectedScore));
        Assert.That(row.PercentageText, Is.EqualTo(expectedPercentage));
        Assert.That(row.Percentage, Is.EqualTo(int.Parse(expectedPercentage.TrimEnd('%'), CultureInfo.InvariantCulture)));
    }

    [Test]
    public void ScoreAndPercentage_WithoutGrade_ShowEmDash()
    {
        var row = CreateRow("Alice");

        Assert.That(row.ScoreText, Is.EqualTo("—"));
        Assert.That(row.PercentageText, Is.EqualTo("—"));
        Assert.That(row.Percentage, Is.Null);
        Assert.That(row.CanViewAnswers, Is.False);
        Assert.That(row.StatusText, Is.EqualTo("В процессе"));
        Assert.That(row.IsSubmitted, Is.False);
    }

    [Test]
    public void CanViewAnswers_OpenedWithScore_ShowsLiveScore()
    {
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Opened,
            QuizContentFixtures.CreatedAt,
            SubmittedAt: null,
            Correct: 0,
            Total: 5,
            FocusLossCount: 2));

        Assert.That(row.CanViewAnswers, Is.True);
        Assert.That(row.ScoreText, Is.EqualTo("0 из 5"));
        Assert.That(row.PercentageText, Is.EqualTo("0%"));
        Assert.That(row.StatusText, Is.EqualTo("В процессе"));
        Assert.That(row.IsSubmitted, Is.False);
        Assert.That(row.FocusLossText, Is.EqualTo("2"));
        Assert.That(row.SubmittedAtText, Is.EqualTo("—"));
    }

    [Test]
    public void StatusText_Submitted_ShowsCompleted()
    {
        var row = CreateSubmittedRow(9, 12);

        Assert.That(row.StatusText, Is.EqualTo("Завершено"));
        Assert.That(row.IsSubmitted, Is.True);
    }

    [Test]
    public void FocusLossText_WithoutCount_ShowsEmDash()
    {
        var row = CreateRow("Alice");

        Assert.That(row.FocusLossText, Is.EqualTo("—"));
        Assert.That(row.FocusLossCount, Is.Null);
    }

    [Test]
    public void FocusLossText_WithCount_ShowsNumber()
    {
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(5),
            Correct: 1,
            Total: 1,
            FocusLossCount: 4));

        Assert.That(row.FocusLossText, Is.EqualTo("4"));
        Assert.That(row.FocusLossCount, Is.EqualTo(4));
    }

    [Test]
    public void FocusLossText_WithZero_ShowsZeroNotEmDash()
    {
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(5),
            Correct: 1,
            Total: 1,
            FocusLossCount: 0));

        Assert.That(row.FocusLossText, Is.EqualTo("0"));
        Assert.That(row.FocusLossCount, Is.EqualTo(0));
    }

    [Test]
    public void ClientComputerText_WithoutAddress_ShowsEmDash()
    {
        var row = CreateRow("Alice");

        Assert.That(row.ClientComputerText, Is.EqualTo("—"));
        Assert.That(row.ClientIpAddress, Is.Null);
    }

    [Test]
    public void ClientComputerText_WithAddress_ShowsAddress()
    {
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(5),
            Correct: 1,
            Total: 1,
            ClientIpAddress: "192.168.0.10"));

        Assert.That(row.ClientComputerText, Is.EqualTo("192.168.0.10"));
        Assert.That(row.ClientIpAddress, Is.EqualTo("192.168.0.10"));
    }

    [Test]
    public void Matches_IncludesClientIpAddress()
    {
        var id = Guid.NewGuid();
        var opened = QuizContentFixtures.CreatedAt;
        var submitted = opened.AddMinutes(5);
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            id,
            "Alice",
            QuizAttemptStatus.Submitted,
            opened,
            submitted,
            Correct: 1,
            Total: 1,
            ClientIpAddress: "192.168.0.10"));

        Assert.That(
            row.Matches(new QuizAttemptSummary(
                id,
                "Alice",
                QuizAttemptStatus.Submitted,
                opened,
                submitted,
                Correct: 1,
                Total: 1,
                ClientIpAddress: "192.168.0.10")),
            Is.True);
        Assert.That(
            row.Matches(new QuizAttemptSummary(
                id,
                "Alice",
                QuizAttemptStatus.Submitted,
                opened,
                submitted,
                Correct: 1,
                Total: 1,
                ClientIpAddress: "192.168.0.11")),
            Is.False);
    }

    [Test]
    public void TryApplyOpenedProgress_AppliesClientIpChange()
    {
        var id = Guid.NewGuid();
        var opened = QuizContentFixtures.CreatedAt;
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            id,
            "Alice",
            QuizAttemptStatus.Opened,
            opened,
            SubmittedAt: null,
            Correct: 0,
            Total: 1,
            ClientIpAddress: "10.0.0.1"));

        Assert.That(
            row.TryApplyOpenedProgress(new QuizAttemptSummary(
                id,
                "Alice",
                QuizAttemptStatus.Opened,
                opened,
                SubmittedAt: null,
                Correct: 0,
                Total: 1,
                ClientIpAddress: "10.0.0.2")),
            Is.True);
        Assert.That(row.ClientIpAddress, Is.EqualTo("10.0.0.2"));
        Assert.That(row.ClientComputerText, Is.EqualTo("10.0.0.2"));
    }

    [Test]
    public void Matches_IncludesProgressUpdatedAt()
    {
        var id = Guid.NewGuid();
        var opened = QuizContentFixtures.CreatedAt;
        var first = opened.AddMinutes(1);
        var second = opened.AddMinutes(2);
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            id,
            "Alice",
            QuizAttemptStatus.Opened,
            opened,
            SubmittedAt: null,
            Correct: 0,
            Total: 1,
            ProgressUpdatedAt: first));

        Assert.That(
            row.Matches(new QuizAttemptSummary(
                id,
                "Alice",
                QuizAttemptStatus.Opened,
                opened,
                SubmittedAt: null,
                Correct: 0,
                Total: 1,
                ProgressUpdatedAt: first)),
            Is.True);
        Assert.That(
            row.Matches(new QuizAttemptSummary(
                id,
                "Alice",
                QuizAttemptStatus.Opened,
                opened,
                SubmittedAt: null,
                Correct: 0,
                Total: 1,
                ProgressUpdatedAt: second)),
            Is.False);

        Assert.That(row.TryApplyOpenedProgress(new QuizAttemptSummary(
            id,
            "Alice",
            QuizAttemptStatus.Opened,
            opened,
            SubmittedAt: null,
            Correct: 0,
            Total: 1,
            ProgressUpdatedAt: second)), Is.True);
        Assert.That(row.ProgressUpdatedAt, Is.EqualTo(second));
        Assert.That(row.ScoreText, Is.EqualTo("0 из 1"));
    }

    [Test]
    public void ScoreAndPercentage_ZeroTotal_ShowScoreButNoPercentage()
    {
        var row = CreateSubmittedRow(0, 0);

        Assert.That(row.ScoreText, Is.EqualTo("0 из 0"));
        Assert.That(row.PercentageText, Is.EqualTo("—"));
        Assert.That(row.Percentage, Is.Null);
    }

    [Test]
    public void MarkText_UsesMarkScaleFromCallback()
    {
        var scale = new MarkScaleContent(
            Guid.NewGuid(),
            "Тест",
            [
                new MarkScaleBand(0, "2"),
                new MarkScaleBand(75, "5")
            ]);
        var row = new QuizAttemptRowViewModel(
            new QuizAttemptSummary(
                Guid.NewGuid(),
                "Alice",
                QuizAttemptStatus.Submitted,
                QuizContentFixtures.CreatedAt,
                QuizContentFixtures.CreatedAt.AddMinutes(5),
                Correct: 9,
                Total: 12),
            markScale: () => scale);

        Assert.That(row.Percentage, Is.EqualTo(75));
        Assert.That(row.MarkText, Is.EqualTo("5"));
    }

    [Test]
    public void MarkText_WhenScaleMissing_ShowsEmDash()
    {
        var row = new QuizAttemptRowViewModel(
            new QuizAttemptSummary(
                Guid.NewGuid(),
                "Alice",
                QuizAttemptStatus.Submitted,
                QuizContentFixtures.CreatedAt,
                QuizContentFixtures.CreatedAt.AddMinutes(5),
                Correct: 9,
                Total: 12),
            markScale: () => null);

        Assert.That(row.MarkText, Is.EqualTo("—"));
    }

    [Test]
    public void MarkText_WithoutScaleCallback_ShowsEmDash()
    {
        var row = CreateSubmittedRow(9, 12);

        Assert.That(row.MarkText, Is.EqualTo("—"));
    }

    [Test]
    public void ShowMarkColumn_RequiresControlModeAndAssignedScale()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz() with
            {
                Mode = QuizMode.Control,
                MarkScaleId = FakeMarkScaleService.Starter().Id
            });
        host.Shell.MarkScales = [FakeMarkScaleService.Starter()];
        var panel = host.Workspace.AttemptsPanel;

        Assert.That(panel.ShowMarkColumn, Is.True);

        host.Editor.Mode = QuizMode.Practice;
        Assert.That(panel.ShowMarkColumn, Is.False);

        host.Editor.Mode = QuizMode.Control;
        host.Editor.MarkScaleId = null;
        Assert.That(panel.ShowMarkColumn, Is.False);
    }

    [Test]
    public void NotifyMarkScaleChanged_RefreshesRowMarkText()
    {
        MarkScaleContent? current = new(
            Guid.NewGuid(),
            "A",
            [
                new MarkScaleBand(0, "A"),
                new MarkScaleBand(90, "B")
            ]);
        using var panel = new QuizAttemptsPanelViewModel(new MainViewModel(), () => null);
        var row = new QuizAttemptRowViewModel(
            new QuizAttemptSummary(
                Guid.NewGuid(),
                "Alice",
                QuizAttemptStatus.Submitted,
                QuizContentFixtures.CreatedAt,
                QuizContentFixtures.CreatedAt.AddMinutes(5),
                Correct: 1,
                Total: 2),
            markScale: () => current);
        panel.Attempts.Add(row);

        Assert.That(row.Percentage, Is.EqualTo(50));
        Assert.That(row.MarkText, Is.EqualTo("A"));

        current = current with
        {
            Bands =
            [
                new MarkScaleBand(0, "X"),
                new MarkScaleBand(90, "Y")
            ]
        };
        panel.NotifyMarkScaleChanged();

        Assert.That(row.MarkText, Is.EqualTo("X"));
    }

    [Test]
    public void DisplayTimeAndTooltip_InProgress_UsesOpenedAt()
    {
        var openedAt = new DateTimeOffset(2026, 10, 17, 0, 21, 36, TimeSpan.Zero);
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Opened,
            openedAt,
            SubmittedAt: null,
            Correct: null,
            Total: null));

        var expectedOpened = openedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);
        Assert.That(row.DisplayTimeText, Is.EqualTo(expectedOpened));
        Assert.That(row.TimeTooltipText, Is.EqualTo($"Открыт: {expectedOpened}"));
    }

    [Test]
    public void DisplayTimeAndTooltip_Submitted_UsesSubmittedAtAndIncludesBoth()
    {
        var openedAt = new DateTimeOffset(2026, 10, 17, 0, 12, 30, TimeSpan.Zero);
        var submittedAt = new DateTimeOffset(2026, 10, 17, 0, 18, 8, TimeSpan.Zero);
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Submitted,
            openedAt,
            submittedAt,
            Correct: 9,
            Total: 12));

        var expectedOpened = openedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);
        var expectedSubmitted = submittedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);
        Assert.That(row.DisplayTimeText, Is.EqualTo(expectedSubmitted));
        Assert.That(
            row.TimeTooltipText,
            Is.EqualTo($"Открыт: {expectedOpened}{Environment.NewLine}Отправлен: {expectedSubmitted}"));
    }

    [Test]
    public void StatusText_OpenedWithQuestionProgress_ShowsQuestionFraction()
    {
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Opened,
            QuizContentFixtures.CreatedAt,
            SubmittedAt: null,
            Correct: null,
            Total: null,
            CurrentQuestion: 7,
            QuestionCount: 12));

        Assert.That(row.StatusText, Is.EqualTo("Вопрос 7/12"));
        Assert.That(row.StatusTooltipText, Is.EqualTo("В процессе — вопрос 7 из 12"));
        Assert.That(row.HasQuestionProgress, Is.True);
        Assert.That(row.QuestionProgressFill.Value, Is.EqualTo(7));
        Assert.That(row.QuestionProgressFill.GridUnitType, Is.EqualTo(GridUnitType.Star));
        Assert.That(row.QuestionProgressRemainder.Value, Is.EqualTo(5));
    }

    [Test]
    public void StatusText_OpenedWithoutQuestionProgress_FallsBackToInProgress()
    {
        var row = CreateRow("Alice");

        Assert.That(row.StatusText, Is.EqualTo("В процессе"));
        Assert.That(row.StatusTooltipText, Is.Null);
        Assert.That(row.HasQuestionProgress, Is.False);
    }

    [Test]
    public void Matches_IncludesQuestionProgress()
    {
        var id = Guid.NewGuid();
        var opened = QuizContentFixtures.CreatedAt;
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            id,
            "Alice",
            QuizAttemptStatus.Opened,
            opened,
            SubmittedAt: null,
            Correct: 0,
            Total: 12,
            CurrentQuestion: 3,
            QuestionCount: 12));

        Assert.That(
            row.Matches(new QuizAttemptSummary(
                id,
                "Alice",
                QuizAttemptStatus.Opened,
                opened,
                SubmittedAt: null,
                Correct: 0,
                Total: 12,
                CurrentQuestion: 3,
                QuestionCount: 12)),
            Is.True);
        Assert.That(
            row.Matches(new QuizAttemptSummary(
                id,
                "Alice",
                QuizAttemptStatus.Opened,
                opened,
                SubmittedAt: null,
                Correct: 0,
                Total: 12,
                CurrentQuestion: 4,
                QuestionCount: 12)),
            Is.False);
    }

    [Test]
    public void TryApplyOpenedProgress_UpdatesQuestionProgressInPlace()
    {
        var id = Guid.NewGuid();
        var opened = QuizContentFixtures.CreatedAt;
        var row = new QuizAttemptRowViewModel(new QuizAttemptSummary(
            id,
            "Alice",
            QuizAttemptStatus.Opened,
            opened,
            SubmittedAt: null,
            Correct: 0,
            Total: 12,
            CurrentQuestion: 1,
            QuestionCount: 12));

        var changed = new List<string>();
        row.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is not null)
            {
                changed.Add(args.PropertyName);
            }
        };

        Assert.That(
            row.TryApplyOpenedProgress(new QuizAttemptSummary(
                id,
                "Alice",
                QuizAttemptStatus.Opened,
                opened,
                SubmittedAt: null,
                Correct: 0,
                Total: 12,
                CurrentQuestion: 7,
                QuestionCount: 12)),
            Is.True);
        Assert.That(row.StatusText, Is.EqualTo("Вопрос 7/12"));
        Assert.That(row.CurrentQuestion, Is.EqualTo(7));
        Assert.That(changed, Does.Contain(nameof(QuizAttemptRowViewModel.StatusText)));
        Assert.That(changed, Does.Contain(nameof(QuizAttemptRowViewModel.QuestionProgressFill)));
    }

    private static QuizAttemptRowViewModel CreateRow(string fullName) =>
        new(new QuizAttemptSummary(
            Guid.NewGuid(),
            fullName,
            QuizAttemptStatus.Opened,
            QuizContentFixtures.CreatedAt,
            SubmittedAt: null,
            Correct: null,
            Total: null));

    private static QuizAttemptRowViewModel CreateSubmittedRow(int correct, int total) =>
        new(new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(5),
            correct,
            total));
}
