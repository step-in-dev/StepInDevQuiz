using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptsPanelViewModelTests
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
    public void ClientIpText_WithoutAddress_ShowsEmDash()
    {
        var row = CreateRow("Alice");

        Assert.That(row.ClientIpText, Is.EqualTo("—"));
        Assert.That(row.ClientIpAddress, Is.Null);
    }

    [Test]
    public void ClientIpText_WithAddress_ShowsAddress()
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

        Assert.That(row.ClientIpText, Is.EqualTo("192.168.0.10"));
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
        Assert.That(row.ClientIpText, Is.EqualTo("10.0.0.2"));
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
    public void TabHeader_ReflectsAttemptCount()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var panel = host.Workspace.AttemptsPanel;

        Assert.That(panel.TabHeader, Is.EqualTo("Результаты"));

        panel.Attempts.Add(CreateRow("Alice"));
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));

        panel.Attempts.Add(CreateRow("Bob"));
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (2)"));

        panel.Attempts.Clear();
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты"));
    }

    [Test]
    public void SwitchingEditor_ClearsStaleAttemptsAndRaisesTabHeaderChanged()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("A"));
        var panel = host.Workspace.AttemptsPanel;
        panel.Attempts.Add(CreateRow("Alice"));
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));

        var headerChanged = 0;
        panel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(QuizAttemptsPanelViewModel.TabHeader))
            {
                headerChanged++;
            }
        };

        var second = new QuizEditorViewModel(
            host.Shell,
            host.Workspace,
            QuizContentFixtures.EmptyQuiz("B"));
        host.Workspace.AttachEditorForTests(second);

        Assert.That(panel.Attempts, Is.Empty);
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты"));
        Assert.That(headerChanged, Is.GreaterThan(0));
    }

    [Test]
    public async Task SwitchingEditor_LoadsNewQuizAttemptsWithoutWaitingForPoll()
    {
        var quizA = QuizContentFixtures.EmptyQuiz("A");
        var quizB = QuizContentFixtures.EmptyQuiz("B");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quizA.Code, QuizMode.Control);
        attempts.SetQuizMode(quizB.Code, QuizMode.Control);
        attempts.Seed(quizA.Id, FakeQuizAttemptService.Summary("Alice"));
        attempts.Seed(quizB.Id, FakeQuizAttemptService.Summary("Bob"));

        var quizService = new FakeQuizService();
        quizService.Seed(quizA);
        quizService.Seed(quizB);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            var editorA = new QuizEditorViewModel(shell, workspace, quizA);
            workspace.AttachEditorForTests(editorA);

            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.Attempts.Count == 1 && panel.Attempts[0].FullName == "Alice");

            var editorB = new QuizEditorViewModel(shell, workspace, quizB);
            workspace.AttachEditorForTests(editorB);

            // Fake attempt I/O completes synchronously, so the new quiz can already be loaded
            // before the next await — the important part is we do not wait for the 2s poll.
            await WaitForAsync(() => panel.Attempts.Count == 1 && panel.Attempts[0].FullName == "Bob");
            Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task UnchangedResync_KeepsSameRowInstance()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var summary = FakeQuizAttemptService.Summary("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, summary);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.Attempts.Count == 1);

            var row = panel.Attempts[0];

            var syncsBefore = panel.AttemptSyncCount;
            panel.NotifySelectedEditorChanged();
            await WaitForAsync(() => panel.AttemptSyncCount > syncsBefore);

            Assert.That(panel.Attempts[0], Is.SameAs(row));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task ChangedAttempt_ReplacesOnlyThatRowInstance()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        var aliceOpened = QuizContentFixtures.CreatedAt;
        var bobOpened = QuizContentFixtures.CreatedAt.AddMinutes(1);
        var alice = new QuizAttemptSummary(
            aliceId,
            "Alice",
            QuizAttemptStatus.Opened,
            aliceOpened,
            SubmittedAt: null,
            Correct: null,
            Total: null);
        var bob = new QuizAttemptSummary(
            bobId,
            "Bob",
            QuizAttemptStatus.Opened,
            bobOpened,
            SubmittedAt: null,
            Correct: null,
            Total: null);

        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.Attempts.Count == 2);

            var aliceRow = panel.Attempts.Single(row => row.Id == aliceId);
            var bobRow = panel.Attempts.Single(row => row.Id == bobId);

            var aliceSubmitted = alice with
            {
                Status = QuizAttemptStatus.Submitted,
                SubmittedAt = aliceOpened.AddMinutes(5),
                Correct = 9,
                Total = 12
            };
            attempts.Seed(quiz.Id, aliceSubmitted, bob);
            var syncsBefore = panel.AttemptSyncCount;
            panel.NotifySelectedEditorChanged();
            await WaitForAsync(() =>
                panel.AttemptSyncCount > syncsBefore
                && panel.Attempts.Any(row => row.Id == aliceId && row.ScoreText == "9 из 12"));

            Assert.That(panel.Attempts.Single(row => row.Id == bobId), Is.SameAs(bobRow));
            Assert.That(panel.Attempts.Single(row => row.Id == aliceId), Is.Not.SameAs(aliceRow));
            Assert.That(panel.Attempts.Single(row => row.Id == aliceId).PercentageText, Is.EqualTo("75%"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task Poll_UpdatesOpenedRowWhenLiveScoreChanges()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var aliceId = Guid.NewGuid();
        var aliceOpened = QuizContentFixtures.CreatedAt;
        var alice = new QuizAttemptSummary(
            aliceId,
            "Alice",
            QuizAttemptStatus.Opened,
            aliceOpened,
            SubmittedAt: null,
            Correct: null,
            Total: null);

        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.Attempts.Count == 1);
            var aliceRow = panel.Attempts[0];
            Assert.That(aliceRow.CanViewAnswers, Is.False);
            Assert.That(aliceRow.ScoreText, Is.EqualTo("—"));

            var live = alice with
            {
                Correct = 1,
                Total = 5,
                FocusLossCount = 3,
                ClientIpAddress = "10.0.0.8"
            };
            attempts.Seed(quiz.Id, live);
            var syncsBefore = panel.AttemptSyncCount;
            panel.NotifySelectedEditorChanged();
            await WaitForAsync(() =>
                panel.AttemptSyncCount > syncsBefore
                && panel.Attempts.Count == 1
                && panel.Attempts[0].ScoreText == "1 из 5");

            var updated = panel.Attempts[0];
            Assert.That(updated, Is.SameAs(aliceRow));
            Assert.That(updated.Status, Is.EqualTo(QuizAttemptStatus.Opened));
            Assert.That(updated.CanViewAnswers, Is.True);
            Assert.That(updated.StatusText, Is.EqualTo("В процессе"));
            Assert.That(updated.FocusLossText, Is.EqualTo("3"));
            Assert.That(updated.ClientIpText, Is.EqualTo("10.0.0.8"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenedAnswers_SameScoreNewerRevision_MarksWindowStaleUntilRefresh()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var aliceId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var aliceOpened = QuizContentFixtures.CreatedAt;
        var firstRevision = aliceOpened.AddMinutes(1);
        var alice = new QuizAttemptSummary(
            aliceId,
            "Alice",
            QuizAttemptStatus.Opened,
            aliceOpened,
            SubmittedAt: null,
            Correct: 0,
            Total: 1,
            ProgressUpdatedAt: firstRevision);

        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        var (firstAnswers, firstGrade, snapshotJson) = CreateDetailJson(questionId, "Paris", isCorrect: false);
        attempts.SeedDetail(
            aliceId,
            new QuizAttemptDetail(aliceId, firstAnswers, firstGrade, snapshotJson));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            SilenceAnswersWindow(panel);
            await WaitForAsync(() => panel.Attempts.Count == 1);

            var aliceRow = panel.Attempts[0];
            await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
            var window = panel.OpenAnswersViewModel;
            Assert.That(window, Is.Not.Null);
            Assert.That(window!.Items[0].AnswerText, Is.EqualTo("Paris"));
            Assert.That(window.IsStale, Is.False);
            Assert.That(attempts.DetailCallCount, Is.EqualTo(1));

            var liveSubmission = new QuizSubmission([new SubmittedAnswer(questionId, null, "Lyon")]);
            var liveGrade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]);
            attempts.SeedDetail(
                aliceId,
                new QuizAttemptDetail(
                    aliceId,
                    JsonSerializer.Serialize(liveSubmission, QuizSnapshotJsonContext.Default.QuizSubmission),
                    JsonSerializer.Serialize(liveGrade, QuizSnapshotJsonContext.Default.QuizGrade),
                    snapshotJson));
            attempts.Seed(
                quiz.Id,
                alice with { ProgressUpdatedAt = firstRevision.AddMinutes(1) });
            var syncsBefore = panel.AttemptSyncCount;
            panel.NotifySelectedEditorChanged();
            await WaitForAsync(() =>
                panel.AttemptSyncCount > syncsBefore
                && panel.OpenAnswersViewModel is { IsStale: true });

            Assert.That(panel.Attempts[0], Is.SameAs(aliceRow));
            Assert.That(window.StaleMessage, Is.EqualTo("Ученик обновил ответы."));
            Assert.That(window.CanRefresh, Is.True);
            Assert.That(window.Items[0].AnswerText, Is.EqualTo("Paris"));
            Assert.That(attempts.DetailCallCount, Is.EqualTo(1));

            await window.RefreshCommand.ExecuteAsync(null);
            Assert.That(window.IsStale, Is.False);
            Assert.That(window.Items[0].AnswerText, Is.EqualTo("Lyon"));
            Assert.That(attempts.DetailCallCount, Is.EqualTo(2));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenedAnswers_SubmitWhileOpen_ShowsSubmittedBannerThenFreezes()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var aliceId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var aliceOpened = QuizContentFixtures.CreatedAt;
        var alice = new QuizAttemptSummary(
            aliceId,
            "Alice",
            QuizAttemptStatus.Opened,
            aliceOpened,
            SubmittedAt: null,
            Correct: 0,
            Total: 1,
            ProgressUpdatedAt: aliceOpened.AddMinutes(1));

        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        var (openedAnswers, openedGrade, snapshotJson) = CreateDetailJson(questionId, "Lyon", isCorrect: false);
        attempts.SeedDetail(
            aliceId,
            new QuizAttemptDetail(aliceId, openedAnswers, openedGrade, snapshotJson));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            SilenceAnswersWindow(panel);
            await WaitForAsync(() => panel.Attempts.Count == 1);

            await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
            var window = panel.OpenAnswersViewModel;
            Assert.That(window, Is.Not.Null);
            Assert.That(window!.Items[0].AnswerText, Is.EqualTo("Lyon"));

            var (submittedAnswers, submittedGrade, _) = CreateDetailJson(questionId, "Paris", isCorrect: true);
            var aliceSubmitted = alice with
            {
                Status = QuizAttemptStatus.Submitted,
                SubmittedAt = aliceOpened.AddMinutes(5),
                Correct = 1,
                Total = 1,
                ProgressUpdatedAt = aliceOpened.AddMinutes(5)
            };
            attempts.Seed(quiz.Id, aliceSubmitted);
            attempts.SeedDetail(
                aliceId,
                new QuizAttemptDetail(aliceId, submittedAnswers, submittedGrade, snapshotJson));
            var syncsBefore = panel.AttemptSyncCount;
            panel.NotifySelectedEditorChanged();
            await WaitForAsync(() =>
                panel.AttemptSyncCount > syncsBefore
                && panel.OpenAnswersViewModel is { StaleMessage: "Попытка отправлена." });

            Assert.That(window.CanRefresh, Is.True);
            Assert.That(window.Items[0].AnswerText, Is.EqualTo("Lyon"));

            await window.RefreshCommand.ExecuteAsync(null);
            Assert.That(window.IsStale, Is.False);
            Assert.That(window.CanRefresh, Is.False);
            Assert.That(window.Status, Is.EqualTo(QuizAttemptStatus.Submitted));
            Assert.That(window.Items[0].AnswerText, Is.EqualTo("Paris"));
            Assert.That(window.Items[0].Verdict, Is.EqualTo("верно"));

            attempts.Seed(
                quiz.Id,
                aliceSubmitted with { ProgressUpdatedAt = aliceOpened.AddMinutes(6) });
            syncsBefore = panel.AttemptSyncCount;
            panel.NotifySelectedEditorChanged();
            await WaitForAsync(() => panel.AttemptSyncCount > syncsBefore);
            Assert.That(window.IsStale, Is.False);
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenedAnswers_DeleteWhileOpen_DisablesRefresh()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var aliceId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var aliceOpened = QuizContentFixtures.CreatedAt;
        var alice = new QuizAttemptSummary(
            aliceId,
            "Alice",
            QuizAttemptStatus.Opened,
            aliceOpened,
            SubmittedAt: null,
            Correct: 0,
            Total: 1,
            ProgressUpdatedAt: aliceOpened.AddMinutes(1));

        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        var (answersJson, gradeJson, snapshotJson) = CreateDetailJson(questionId);
        attempts.SeedDetail(
            aliceId,
            new QuizAttemptDetail(aliceId, answersJson, gradeJson, snapshotJson));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            SilenceAnswersWindow(panel);
            await WaitForAsync(() => panel.Attempts.Count == 1);

            await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
            var window = panel.OpenAnswersViewModel;
            Assert.That(window, Is.Not.Null);

            attempts.Seed(quiz.Id);
            var syncsBefore = panel.AttemptSyncCount;
            panel.NotifySelectedEditorChanged();
            await WaitForAsync(() =>
                panel.AttemptSyncCount > syncsBefore
                && panel.OpenAnswersViewModel is { IsDeleted: true });

            Assert.That(window!.StaleMessage, Is.EqualTo("Результат удалён."));
            Assert.That(window.CanRefresh, Is.False);
            Assert.That(window.RefreshCommand.CanExecute(null), Is.False);
            Assert.That(window.Items[0].AnswerText, Is.EqualTo("Paris"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task SubmittedAnswers_DeleteWhileOpen_ShowsDeletedBanner()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var aliceId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var aliceOpened = QuizContentFixtures.CreatedAt;
        var alice = new QuizAttemptSummary(
            aliceId,
            "Alice",
            QuizAttemptStatus.Submitted,
            aliceOpened,
            aliceOpened.AddMinutes(5),
            Correct: 1,
            Total: 1,
            ProgressUpdatedAt: aliceOpened.AddMinutes(5));

        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        var (answersJson, gradeJson, snapshotJson) = CreateDetailJson(questionId);
        attempts.SeedDetail(
            aliceId,
            new QuizAttemptDetail(aliceId, answersJson, gradeJson, snapshotJson));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            SilenceAnswersWindow(panel);
            await WaitForAsync(() => panel.Attempts.Count == 1);

            await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
            var window = panel.OpenAnswersViewModel;
            Assert.That(window, Is.Not.Null);
            Assert.That(window!.Status, Is.EqualTo(QuizAttemptStatus.Submitted));

            attempts.Seed(quiz.Id);
            var syncsBefore = panel.AttemptSyncCount;
            panel.NotifySelectedEditorChanged();
            await WaitForAsync(() =>
                panel.AttemptSyncCount > syncsBefore
                && panel.OpenAnswersViewModel is { IsDeleted: true });

            Assert.That(window.StaleMessage, Is.EqualTo("Результат удалён."));
            Assert.That(window.CanRefresh, Is.False);
            Assert.That(window.RefreshCommand.CanExecute(null), Is.False);
            Assert.That(window.Items[0].AnswerText, Is.EqualTo("Paris"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_ShowsLoadingWindowBeforeGetDetailReturns()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            var shown = 0;
            panel.ShowAnswers = vm =>
            {
                shown++;
                Assert.That(vm.ShowLoading, Is.True);
                Assert.That(vm.Items, Is.Empty);
            };
            panel.ActivateAnswers = () => { };
            panel.CloseAnswers = () => { };
            await WaitForAsync(() => panel.Attempts.Count == 1);

            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            attempts.DetailDelay = gate.Task;
            var openTask = panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
            await WaitForAsync(() => shown == 1 && panel.OpenAnswersViewModel is { ShowLoading: true });

            gate.TrySetResult();
            await openTask;

            Assert.That(shown, Is.EqualTo(1));
            Assert.That(panel.OpenAnswersViewModel!.ShowLoading, Is.False);
            Assert.That(panel.OpenAnswersViewModel.Items, Has.Count.EqualTo(1));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_OpenBWhileAliceLoading_ShowsBobLoadingImmediately()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var bob = ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        SeedOpenedDetail(attempts, alice.Id, "Paris");
        SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            var shown = new List<Guid>();
            panel.ShowAnswers = vm => shown.Add(vm.AttemptId);
            panel.ActivateAnswers = () => { };
            panel.CloseAnswers = () => { };
            await WaitForAsync(() => panel.Attempts.Count == 2);

            var aliceRow = panel.Attempts.Single(row => row.FullName == "Alice");
            var bobRow = panel.Attempts.Single(row => row.FullName == "Bob");
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            attempts.DetailDelay = gate.Task;

            var aliceTask = panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
            await WaitForAsync(() =>
                shown.Count == 1
                && panel.OpenAnswersViewModel is { ShowLoading: true });

            var bobTask = panel.OpenAnswersCommand.ExecuteAsync(bobRow);
            await aliceTask;
            await WaitForAsync(() =>
                attempts.DetailCallCount >= 2
                && panel.OpenAnswersViewModel is { AttemptId: var id }
                && id == bob.Id);

            Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(bob.Id));
            Assert.That(panel.OpenAnswersViewModel.ShowLoading, Is.True);
            Assert.That(panel.OpenAnswersViewModel.Items, Is.Empty);
            Assert.That(shown, Is.EqualTo(new[] { alice.Id, bob.Id }));

            gate.TrySetResult();
            await bobTask;

            var bobWindow = panel.OpenAnswersViewModel;
            Assert.That(bobWindow, Is.Not.Null);
            Assert.That(bobWindow.AttemptId, Is.EqualTo(bob.Id));
            Assert.That(bobWindow.ShowLoading, Is.False);
            Assert.That(bobWindow.Items[0].AnswerText, Is.EqualTo("Lyon"));
            Assert.That(shown, Is.EqualTo(new[] { alice.Id, bob.Id }));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_OpenBWhileAliceLoading_ClickAlice_RetriesAlice()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var bob = ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        SeedOpenedDetail(attempts, alice.Id, "Paris");
        SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            SilenceAnswersWindow(panel);
            await WaitForAsync(() => panel.Attempts.Count == 2);

            var aliceRow = panel.Attempts.Single(row => row.FullName == "Alice");
            var bobRow = panel.Attempts.Single(row => row.FullName == "Bob");
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            attempts.DetailDelay = gate.Task;

            var aliceTask = panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
            await WaitForAsync(() => panel.OpenAnswersViewModel is { AttemptId: var id } && id == alice.Id);
            var bobTask = panel.OpenAnswersCommand.ExecuteAsync(bobRow);
            await aliceTask;
            await WaitForAsync(() => panel.OpenAnswersViewModel is { AttemptId: var id } && id == bob.Id);

            var aliceRetry = panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
            await WaitForAsync(() => attempts.DetailCallCount >= 3);
            gate.TrySetResult();
            await aliceRetry;
            await bobTask;

            Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(alice.Id));
            Assert.That(panel.OpenAnswersViewModel.HasError, Is.False);
            Assert.That(panel.OpenAnswersViewModel.Items[0].AnswerText, Is.EqualTo("Paris"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task SwitchingQuiz_ClosesAnswersWindow()
    {
        var quizA = QuizContentFixtures.EmptyQuiz("A");
        var quizB = QuizContentFixtures.EmptyQuiz("B");
        var questionId = Guid.NewGuid();
        var alice = new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Opened,
            QuizContentFixtures.CreatedAt,
            SubmittedAt: null,
            Correct: 0,
            Total: 1,
            ProgressUpdatedAt: QuizContentFixtures.CreatedAt.AddMinutes(1));

        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quizA.Code, QuizMode.Control);
        attempts.SetQuizMode(quizB.Code, QuizMode.Control);
        attempts.Seed(quizA.Id, alice);
        var (answersJson, gradeJson, snapshotJson) = CreateDetailJson(questionId);
        attempts.SeedDetail(
            alice.Id,
            new QuizAttemptDetail(alice.Id, answersJson, gradeJson, snapshotJson));

        var quizService = new FakeQuizService();
        quizService.Seed(quizA);
        quizService.Seed(quizB);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quizA));
            var panel = workspace.AttemptsPanel;
            var closed = false;
            panel.ShowAnswers = _ => { };
            panel.CloseAnswers = () => closed = true;
            await WaitForAsync(() => panel.Attempts.Count == 1);

            await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
            Assert.That(panel.OpenAnswersViewModel, Is.Not.Null);

            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quizB));
            await WaitForAsync(() => closed && panel.OpenAnswersViewModel is null);
            Assert.That(closed, Is.True);
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_WindowOpenForA_OpenB_ReplacesSnapshot()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var bob = ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        SeedOpenedDetail(attempts, alice.Id, "Paris");
        SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            var shown = new List<Guid>();
            panel.ShowAnswers = vm => shown.Add(vm.AttemptId);
            panel.ActivateAnswers = () => { };
            panel.CloseAnswers = () => { };
            await WaitForAsync(() => panel.Attempts.Count == 2);

            var aliceRow = panel.Attempts.Single(row => row.FullName == "Alice");
            var bobRow = panel.Attempts.Single(row => row.FullName == "Bob");
            await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
            await panel.OpenAnswersCommand.ExecuteAsync(bobRow);

            Assert.That(panel.OpenAnswersViewModel, Is.Not.Null);
            Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(bob.Id));
            Assert.That(panel.OpenAnswersViewModel.Items[0].AnswerText, Is.EqualTo("Lyon"));
            Assert.That(shown, Is.EqualTo(new[] { alice.Id, bob.Id }));
            Assert.That(attempts.DetailCallCount, Is.EqualTo(2));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_SameStudentWhileOpen_ActivatesWithoutReload()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            var activated = 0;
            panel.ShowAnswers = _ => { };
            panel.ActivateAnswers = () => activated++;
            panel.CloseAnswers = () => { };
            await WaitForAsync(() => panel.Attempts.Count == 1);

            var aliceRow = panel.Attempts[0];
            await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
            Assert.That(attempts.DetailCallCount, Is.EqualTo(1));
            Assert.That(activated, Is.EqualTo(0));

            await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
            Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(alice.Id));
            Assert.That(attempts.DetailCallCount, Is.EqualTo(1));
            Assert.That(activated, Is.EqualTo(1));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_CloseDuringInFlightOpen_DoesNotReshowAfterLoad()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            var shown = 0;
            panel.ShowAnswers = _ => shown++;
            panel.ActivateAnswers = () => { };
            panel.CloseAnswers = () => { };
            await WaitForAsync(() => panel.Attempts.Count == 1);

            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            attempts.DetailDelay = gate.Task;
            var openTask = panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
            await WaitForAsync(() =>
                attempts.DetailCallCount >= 1
                && panel.OpenAnswersViewModel is { ShowLoading: true });

            panel.NotifyAnswersWindowClosed();
            gate.TrySetResult();
            await openTask;

            Assert.That(shown, Is.EqualTo(1));
            Assert.That(panel.OpenAnswersViewModel, Is.Null);
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_OpenBThenClose_DoesNotReshowAfterLoad()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var bob = ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        SeedOpenedDetail(attempts, alice.Id, "Paris");
        SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            var shown = new List<Guid>();
            panel.ShowAnswers = vm => shown.Add(vm.AttemptId);
            panel.ActivateAnswers = () => { };
            panel.CloseAnswers = () => { };
            await WaitForAsync(() => panel.Attempts.Count == 2);

            var aliceRow = panel.Attempts.Single(row => row.FullName == "Alice");
            var bobRow = panel.Attempts.Single(row => row.FullName == "Bob");
            await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
            Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(alice.Id));

            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            attempts.DetailDelay = gate.Task;
            var bobTask = panel.OpenAnswersCommand.ExecuteAsync(bobRow);
            await WaitForAsync(() => attempts.DetailCallCount >= 2);

            panel.NotifyAnswersWindowClosed();
            gate.TrySetResult();
            await bobTask;

            Assert.That(shown, Is.EqualTo(new[] { alice.Id, bob.Id }));
            Assert.That(panel.OpenAnswersViewModel, Is.Null);
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_OpenBThenClickA_ReloadsAlice()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var bob = ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        SeedOpenedDetail(attempts, alice.Id, "Paris");
        SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            var shown = new List<Guid>();
            panel.ShowAnswers = vm => shown.Add(vm.AttemptId);
            panel.ActivateAnswers = () => { };
            panel.CloseAnswers = () => { };
            await WaitForAsync(() => panel.Attempts.Count == 2);

            var aliceRow = panel.Attempts.Single(row => row.FullName == "Alice");
            var bobRow = panel.Attempts.Single(row => row.FullName == "Bob");
            await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);

            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            attempts.DetailDelay = gate.Task;
            var bobTask = panel.OpenAnswersCommand.ExecuteAsync(bobRow);
            await WaitForAsync(() =>
                attempts.DetailCallCount >= 2
                && panel.OpenAnswersViewModel is { AttemptId: var id }
                && id == bob.Id);

            var aliceRetry = panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
            await WaitForAsync(() => attempts.DetailCallCount >= 3);
            gate.TrySetResult();
            await aliceRetry;
            await bobTask;

            Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(alice.Id));
            Assert.That(panel.OpenAnswersViewModel.Items[0].AnswerText, Is.EqualTo("Paris"));
            Assert.That(shown, Is.EqualTo(new[] { alice.Id, bob.Id, alice.Id }));
            Assert.That(attempts.DetailCallCount, Is.EqualTo(3));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_OpenBWhileAliceRefreshInFlight_CancelsAliceGetDetail()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var bob = ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        SeedOpenedDetail(attempts, alice.Id, "Paris");
        SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            SilenceAnswersWindow(panel);
            await WaitForAsync(() => panel.Attempts.Count == 2);

            var aliceRow = panel.Attempts.Single(row => row.FullName == "Alice");
            var bobRow = panel.Attempts.Single(row => row.FullName == "Bob");
            await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
            var aliceWindow = panel.OpenAnswersViewModel;
            Assert.That(aliceWindow, Is.Not.Null);
            Assert.That(attempts.DetailCallCount, Is.EqualTo(1));

            attempts.Seed(
                quiz.Id,
                alice with { ProgressUpdatedAt = QuizContentFixtures.CreatedAt.AddMinutes(2) },
                bob);
            var syncsBefore = panel.AttemptSyncCount;
            panel.NotifySelectedEditorChanged();
            await WaitForAsync(() =>
                panel.AttemptSyncCount > syncsBefore
                && aliceWindow is { CanRefresh: true });

            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            attempts.DetailDelay = gate.Task;
            var refresh = aliceWindow!.RefreshCommand.ExecuteAsync(null);
            await WaitForAsync(() => attempts.DetailCallCount >= 2 && aliceWindow.IsLoading);

            var bobTask = panel.OpenAnswersCommand.ExecuteAsync(bobRow);
            await WaitForAsync(() => !aliceWindow.IsLoading);
            await refresh;

            Assert.That(aliceWindow.Items[0].AnswerText, Is.EqualTo("Paris"));
            Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(bob.Id));
            Assert.That(panel.OpenAnswersViewModel.ShowLoading, Is.True);

            gate.TrySetResult();
            await bobTask;
            Assert.That(panel.OpenAnswersViewModel.Items[0].AnswerText, Is.EqualTo("Lyon"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_FailedGetDetail_RetryFromSameRow()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            SilenceAnswersWindow(panel);
            await WaitForAsync(() => panel.Attempts.Count == 1);

            var aliceRow = panel.Attempts[0];
            await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
            var failed = panel.OpenAnswersViewModel;
            Assert.That(failed, Is.Not.Null);
            Assert.That(failed!.HasError, Is.True);
            Assert.That(failed.ErrorText, Is.EqualTo("Не удалось загрузить ответы."));
            Assert.That(failed.RefreshCommand.CanExecute(null), Is.True);
            Assert.That(attempts.DetailCallCount, Is.EqualTo(1));

            SeedOpenedDetail(attempts, alice.Id, "Paris");
            await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);

            Assert.That(panel.OpenAnswersViewModel, Is.Not.Null);
            Assert.That(panel.OpenAnswersViewModel!.HasError, Is.False);
            Assert.That(panel.OpenAnswersViewModel.Items[0].AnswerText, Is.EqualTo("Paris"));
            Assert.That(attempts.DetailCallCount, Is.EqualTo(2));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_FailedGetDetail_RetryFromRefresh()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            SilenceAnswersWindow(panel);
            await WaitForAsync(() => panel.Attempts.Count == 1);

            await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
            var window = panel.OpenAnswersViewModel;
            Assert.That(window!.HasError, Is.True);
            Assert.That(window.ShowLoading, Is.False);

            SeedOpenedDetail(attempts, alice.Id, "Paris");
            await window.RefreshCommand.ExecuteAsync(null);

            Assert.That(window.HasError, Is.False);
            Assert.That(window.Items[0].AnswerText, Is.EqualTo("Paris"));
            Assert.That(attempts.DetailCallCount, Is.EqualTo(2));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenAnswers_DisposeDuringLoad_CompletesWithoutThrow()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
        var panel = workspace.AttemptsPanel;
        SilenceAnswersWindow(panel);
        await WaitForAsync(() => panel.Attempts.Count == 1);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        attempts.DetailDelay = gate.Task;
        try
        {
            var openTask = panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
            await WaitForAsync(() => attempts.DetailCallCount >= 1);

            panel.Dispose();
            gate.TrySetResult();
            await openTask;
            Assert.That(panel.OpenAnswersViewModel, Is.Null);
        }
        finally
        {
            panel.Dispose();
        }
    }

    [Test]
    public async Task SwitchingEditor_WhenCollectionDisabled_ShowsCollectionOffMessage()
    {
        var quizA = QuizContentFixtures.EmptyQuiz("A");
        var quizB = QuizContentFixtures.EmptyQuiz("B");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quizA.Code, QuizMode.Practice);
        attempts.SetQuizMode(quizB.Code, QuizMode.Practice);

        var quizService = new FakeQuizService();
        quizService.Seed(quizA);
        quizService.Seed(quizB);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            var panel = workspace.AttemptsPanel;
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quizA));
            await WaitForAsync(() =>
                panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quizB));
            await WaitForAsync(() =>
                panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

            Assert.That(panel.Attempts, Is.Empty);
            Assert.That(panel.HasAttempts, Is.False);
            Assert.That(
                panel.EmptyMessage,
                Is.EqualTo(QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage));
            Assert.That(panel.EmptyMessage, Is.Not.EqualTo("Пока нет попыток."));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task DisablingCollectionWhileSelected_ShowsCollectionOffMessageAndClearsAttempts()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, FakeQuizAttemptService.Summary("Alice"));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            var panel = workspace.AttemptsPanel;
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            await WaitForAsync(() => panel.Attempts.Count == 1);

            attempts.SetQuizMode(quiz.Code, QuizMode.Practice);
            panel.NotifySelectedEditorChanged();

            await WaitForAsync(() =>
                panel.Attempts.Count == 0
                && panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

            Assert.That(panel.HasAttempts, Is.False);
            Assert.That(
                panel.EmptyMessage,
                Is.EqualTo(QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task RefreshNow_AfterCollectionDisabled_UpdatesWithoutWaitingForPoll()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, FakeQuizAttemptService.Summary("Alice"));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            var panel = workspace.AttemptsPanel;
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            await WaitForAsync(() => panel.Attempts.Count == 1);

            attempts.SetQuizMode(quiz.Code, QuizMode.Practice);
            panel.RefreshNow();

            await WaitForAsync(() =>
                panel.Attempts.Count == 0
                && panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

            Assert.That(panel.HasAttempts, Is.False);
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task SavingQuizPracticeMode_RefreshesResultsPanel()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, FakeQuizAttemptService.Summary("Alice"));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);
        attempts.QuizService = quizService;

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            var panel = workspace.AttemptsPanel;
            var editor = new QuizEditorViewModel(shell, workspace, quiz);
            workspace.AttachEditorForTests(editor);
            await WaitForAsync(() => panel.Attempts.Count == 1);

            editor.SetModeCommand.Execute(QuizMode.Practice);
            await editor.SaveQuietAsync();

            await WaitForAsync(() =>
                panel.Attempts.Count == 0
                && panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

            Assert.That(quizService.LastSaved?.Mode, Is.EqualTo(QuizMode.Practice));
            Assert.That(panel.HasAttempts, Is.False);
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task SavingQuizPracticeMode_WhileAnswersOpen_ClosesWindow()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);
        attempts.QuizService = quizService;

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            var panel = workspace.AttemptsPanel;
            var closed = false;
            panel.ShowAnswers = _ => { };
            panel.CloseAnswers = () => closed = true;
            var editor = new QuizEditorViewModel(shell, workspace, quiz);
            workspace.AttachEditorForTests(editor);
            await WaitForAsync(() => panel.Attempts.Count == 1);

            await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
            Assert.That(panel.OpenAnswersViewModel, Is.Not.Null);

            editor.SetModeCommand.Execute(QuizMode.Practice);
            await editor.SaveQuietAsync();

            await WaitForAsync(() =>
                closed
                && panel.OpenAnswersViewModel is null
                && panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

            Assert.That(closed, Is.True);
            Assert.That(panel.OpenAnswersViewModel, Is.Null);
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task DeleteAttemptCommand_WhenConfirmed_RemovesRow()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = FakeQuizAttemptService.Summary("Alice");
        var bob = FakeQuizAttemptService.Summary("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            var panel = workspace.AttemptsPanel;
            panel.ConfirmAsync = (_, _) => Task.FromResult(true);
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            await WaitForAsync(() => panel.Attempts.Count == 2);

            var aliceRow = panel.Attempts.Single(row => row.Id == alice.Id);
            await panel.DeleteAttemptCommand.ExecuteAsync(aliceRow);

            await WaitForAsync(() =>
                panel.Attempts.Count == 1 && panel.Attempts[0].Id == bob.Id);
            Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task DeleteAttemptCommand_WhenCancelled_KeepsRow()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = FakeQuizAttemptService.Summary("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            var panel = workspace.AttemptsPanel;
            panel.ConfirmAsync = (_, _) => Task.FromResult(false);
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            await WaitForAsync(() => panel.Attempts.Count == 1);

            await panel.DeleteAttemptCommand.ExecuteAsync(panel.Attempts[0]);

            Assert.That(panel.Attempts, Has.Count.EqualTo(1));
            Assert.That(panel.Attempts[0].Id, Is.EqualTo(alice.Id));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task ClearAttemptsCommand_WhenConfirmed_RemovesAllRows()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(
            quiz.Id,
            FakeQuizAttemptService.Summary("Alice"),
            FakeQuizAttemptService.Summary("Bob"));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            var panel = workspace.AttemptsPanel;
            panel.ConfirmAsync = (_, _) => Task.FromResult(true);
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            await WaitForAsync(() => panel.Attempts.Count == 2);
            Assert.That(panel.ClearAttemptsCommand.CanExecute(null), Is.True);

            await panel.ClearAttemptsCommand.ExecuteAsync(null);

            await WaitForAsync(() => panel.Attempts.Count == 0);
            Assert.That(panel.HasAttempts, Is.False);
            Assert.That(panel.ClearAttemptsCommand.CanExecute(null), Is.False);
            Assert.That(panel.TabHeader, Is.EqualTo("Результаты"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task ClearAttemptsCommand_WhileAnswersOpen_ShowsDeletedBanner()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            panel.ConfirmAsync = (_, _) => Task.FromResult(true);
            var closed = false;
            panel.ShowAnswers = _ => { };
            panel.CloseAnswers = () => closed = true;
            await WaitForAsync(() => panel.Attempts.Count == 1);

            await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
            var window = panel.OpenAnswersViewModel;
            Assert.That(window, Is.Not.Null);

            await panel.ClearAttemptsCommand.ExecuteAsync(null);
            await WaitForAsync(() =>
                panel.Attempts.Count == 0
                && panel.OpenAnswersViewModel is { IsDeleted: true });

            Assert.That(closed, Is.False);
            Assert.That(window!.StaleMessage, Is.EqualTo("Результат удалён."));
            Assert.That(window.RefreshCommand.CanExecute(null), Is.False);
            Assert.That(panel.OpenAnswersViewModel, Is.SameAs(window));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task ClearAttemptsCommand_WhenCancelled_KeepsRows()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(
            quiz.Id,
            FakeQuizAttemptService.Summary("Alice"),
            FakeQuizAttemptService.Summary("Bob"));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            var panel = workspace.AttemptsPanel;
            panel.ConfirmAsync = (_, _) => Task.FromResult(false);
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            await WaitForAsync(() => panel.Attempts.Count == 2);

            await panel.ClearAttemptsCommand.ExecuteAsync(null);

            Assert.That(panel.Attempts, Has.Count.EqualTo(2));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task SwitchDuringInFlightList_DoesNotRestorePreviousQuizRows()
    {
        var quizA = QuizContentFixtures.EmptyQuiz("A");
        var quizB = QuizContentFixtures.EmptyQuiz("B");
        var listGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = new FakeQuizAttemptService
        {
            ListDelay = listGate.Task
        };
        attempts.SetQuizMode(quizA.Code, QuizMode.Control);
        attempts.SetQuizMode(quizB.Code, QuizMode.Control);
        attempts.Seed(quizA.Id, FakeQuizAttemptService.Summary("Alice"));
        attempts.Seed(quizB.Id, FakeQuizAttemptService.Summary("Bob"));

        var quizService = new FakeQuizService();
        quizService.Seed(quizA);
        quizService.Seed(quizB);

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => quizService)
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            var panel = workspace.AttemptsPanel;
            var editorA = new QuizEditorViewModel(shell, workspace, quizA);
            workspace.AttachEditorForTests(editorA);

            // Give the blocked list call a moment to start for quiz A.
            await Task.Delay(50);

            var editorB = new QuizEditorViewModel(shell, workspace, quizB);
            workspace.AttachEditorForTests(editorB);
            Assert.That(panel.Attempts, Is.Empty);

            listGate.SetResult();

            await WaitForAsync(() => panel.Attempts.Count == 1 && panel.Attempts[0].FullName == "Bob");
            Assert.That(panel.Attempts.Select(row => row.FullName), Does.Not.Contain("Alice"));
            Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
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

    [Test]
    public void AttemptAnswersReview_IncludesFullPromptAndMatchingPairs()
    {
        var questionId = Guid.NewGuid();
        var leftId = Guid.NewGuid();
        var rightId = Guid.NewGuid();
        var prompt =
            "Соотнесите понятия: Робот, поле, обстановка и клетка с рисунком домика. "
            + "Ответ должен включать все четыре пары полностью, без сокращений, "
            + "и ещё пояснение, зачем нужен каждый термин в учебной формулировке.";
        Assert.That(prompt.Length, Is.GreaterThan(120));

        var answerLeft =
            "Робот → синий квадрат, который перемещается по полю из клеток";
        var answerRight =
            "клетка с рисунком домика → место, куда приходит Робот в конце выполнения программы";

        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    prompt,
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(leftId, "Робот", false, "синий квадрат, который перемещается по полю из клеток"),
                        new QuizSnapshotChoice(rightId, "клетка с рисунком домика", false, "место, куда приходит Робот в конце выполнения программы")
                    ])
            ]);
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, [leftId, rightId], null)]);
        var grade = new QuizGrade(1, 1, [new QuestionGrade(questionId, true)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items, Has.Count.EqualTo(1));
        Assert.That(items[0].Prompt, Is.EqualTo(prompt));
        Assert.That(items[0].HeaderText, Does.Contain(prompt));
        Assert.That(items[0].HeaderText, Does.Not.Contain("…"));
        Assert.That(items[0].Verdict, Is.EqualTo("верно"));
        Assert.That(items[0].IsCorrect, Is.True);
        Assert.That(items[0].IsIncorrect, Is.False);
        Assert.That(items[0].HasVerdict, Is.True);
        Assert.That(items[0].AnswerText, Does.Contain(answerLeft));
        Assert.That(items[0].AnswerText, Does.Contain(answerRight));
    }

    [Test]
    public void AttemptAnswersReview_WrongAnswerShowsIncorrect()
    {
        var questionId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Capital?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "Lyon")]);
        var grade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items[0].Verdict, Is.EqualTo("неверно"));
        Assert.That(items[0].IsIncorrect, Is.True);
        Assert.That(items[0].IsCorrect, Is.False);
        Assert.That(items[0].HasVerdict, Is.True);
        Assert.That(items[0].AnswerText, Is.EqualTo("Lyon"));
        Assert.That(items[0].HeaderText, Does.Contain("неверно"));
    }

    [Test]
    public void AttemptAnswersReview_MissingAnswerHidesVerdict()
    {
        var answeredId = Guid.NewGuid();
        var missingId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    answeredId,
                    "Capital?",
                    QuestionType.OpenText,
                    "Paris",
                    []),
                new QuizSnapshotQuestion(
                    missingId,
                    "River?",
                    QuestionType.OpenText,
                    "Seine",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(answeredId, null, "Paris")]);
        var grade = new QuizGrade(
            1,
            2,
            [new QuestionGrade(answeredId, true), new QuestionGrade(missingId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items[0].Verdict, Is.EqualTo("верно"));
        Assert.That(items[1].Verdict, Is.EqualTo(string.Empty));
        Assert.That(items[1].HasVerdict, Is.False);
        Assert.That(items[1].IsCorrect, Is.False);
        Assert.That(items[1].IsIncorrect, Is.False);
        Assert.That(items[1].AnswerText, Is.EqualTo("—"));
        Assert.That(items[1].HeaderText, Does.Not.Contain("—"));
        Assert.That(items[1].HeaderText, Does.Not.Contain("неверно"));
    }

    [Test]
    public void AttemptAnswersReview_BlankOpenTextHidesVerdict()
    {
        var questionId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Capital?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "   ")]);
        var grade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items[0].Verdict, Is.EqualTo(string.Empty));
        Assert.That(items[0].HasVerdict, Is.False);
        Assert.That(items[0].AnswerText, Is.EqualTo("—"));
    }

    [Test]
    public void AttemptAnswersReview_KeepsPromptNewlines()
    {
        var questionId = Guid.NewGuid();
        var prompt = "Что выведет программа?\n\n```\nprint(1)\n```";
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    prompt,
                    QuestionType.OpenText,
                    "1",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "1")]);
        var grade = new QuizGrade(1, 1, [new QuestionGrade(questionId, true)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items[0].Prompt, Is.EqualTo(prompt));
        Assert.That(items[0].Prompt, Does.Contain('\n'));
        Assert.That(items[0].HeaderText, Does.Contain("print(1)"));
    }

    [Test]
    public void AttemptAnswersReview_MatchingShowsChosenMeaningsNotCanonicalPairs()
    {
        var questionId = Guid.NewGuid();
        var photosynthesisId = Guid.NewGuid();
        var respirationId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Соотнесите термины",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(
                            photosynthesisId,
                            "photosynthesis",
                            false,
                            "plants make food from light"),
                        new QuizSnapshotChoice(
                            respirationId,
                            "respiration",
                            false,
                            "cells release energy")
                    ])
            ]);
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, [respirationId, photosynthesisId], null)]);
        var grade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items, Has.Count.EqualTo(1));
        Assert.That(items[0].AnswerText, Does.Contain("photosynthesis → cells release energy"));
        Assert.That(items[0].AnswerText, Does.Contain("respiration → plants make food from light"));
        Assert.That(items[0].AnswerText, Does.Not.Contain("photosynthesis → plants make food from light"));
        Assert.That(items[0].AnswerText, Does.Not.Contain("respiration → cells release energy"));
    }

    [Test]
    public void AttemptAnswersReview_MatchingHolesStayOnTheEmptyTerm()
    {
        var questionId = Guid.NewGuid();
        var photosynthesisId = Guid.NewGuid();
        var respirationId = Guid.NewGuid();
        var transpirationId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Соотнесите термины",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(
                            photosynthesisId,
                            "photosynthesis",
                            false,
                            "plants make food from light"),
                        new QuizSnapshotChoice(
                            respirationId,
                            "respiration",
                            false,
                            "cells release energy"),
                        new QuizSnapshotChoice(
                            transpirationId,
                            "transpiration",
                            false,
                            "water leaves the plant")
                    ])
            ]);
        var submission = new QuizSubmission(
            [new SubmittedAnswer(
                questionId,
                [Guid.Empty, respirationId, photosynthesisId],
                null)]);
        var grade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items, Has.Count.EqualTo(1));
        Assert.That(items[0].AnswerText, Does.Contain("photosynthesis → —"));
        Assert.That(items[0].AnswerText, Does.Contain("respiration → cells release energy"));
        Assert.That(items[0].AnswerText, Does.Contain("transpiration → plants make food from light"));
        Assert.That(items[0].AnswerText, Does.Not.Contain("photosynthesis → cells release energy"));
        Assert.That(items[0].Verdict, Is.EqualTo("неверно"));
    }

    [Test]
    public void AttemptAnswersReview_CompactedMatchingDoesNotZipOntoTerms()
    {
        var questionId = Guid.NewGuid();
        var photosynthesisId = Guid.NewGuid();
        var respirationId = Guid.NewGuid();
        var transpirationId = Guid.NewGuid();
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Соотнесите термины",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new QuizSnapshotChoice(
                            photosynthesisId,
                            "photosynthesis",
                            false,
                            "plants make food from light"),
                        new QuizSnapshotChoice(
                            respirationId,
                            "respiration",
                            false,
                            "cells release energy"),
                        new QuizSnapshotChoice(
                            transpirationId,
                            "transpiration",
                            false,
                            "water leaves the plant")
                    ])
            ]);
        var submission = new QuizSubmission(
            [new SubmittedAnswer(questionId, [respirationId, photosynthesisId], null)]);
        var grade = new QuizGrade(0, 1, [new QuestionGrade(questionId, false)]);
        var detail = new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));

        var items = AttemptAnswersReview.Build(detail);

        Assert.That(items[0].AnswerText, Does.Contain("cells release energy"));
        Assert.That(items[0].AnswerText, Does.Contain("plants make food from light"));
        Assert.That(items[0].AnswerText, Does.Not.Contain("photosynthesis →"));
        Assert.That(items[0].AnswerText, Does.Not.Contain("respiration →"));
    }

    [Test]
    public async Task OpenClassDiscussionCommand_BuildsUrlForQuiz()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => new FakeQuizService())
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.HasSubmittedAttempts);

            Guid? capturedQuiz = null;
            Guid? capturedQuestion = null;
            var capturedHardest = false;
            string? launched = null;
            panel.BuildReviewUrlAsync = (id, question, hardest) =>
            {
                capturedQuiz = id;
                capturedQuestion = question;
                capturedHardest = hardest;
                return Task.FromResult($"http://127.0.0.1:9/review/{id:D}?token=t");
            };
            panel.LaunchReviewUrlAsync = url =>
            {
                launched = url;
                return Task.CompletedTask;
            };

            await panel.OpenClassDiscussionCommand.ExecuteAsync(null);

            Assert.That(capturedQuiz, Is.EqualTo(quiz.Id));
            Assert.That(capturedQuestion, Is.Null);
            Assert.That(capturedHardest, Is.False);
            Assert.That(launched, Does.Contain(quiz.Id.ToString("D")));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task ShowErrorAnalysis_LoadsReportLazilyThenSkipsUnchangedRevision()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(quiz.Id, new QuizAnalyticsReport(
            quiz.Id,
            quiz.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    quiz.Questions[0].Id,
                    1,
                    quiz.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    1,
                    0,
                    0,
                    100)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => new FakeQuizService())
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .AddScoped<IQuizAnalyticsService>(_ => analytics)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.HasSubmittedAttempts);
            Assert.That(analytics.GetReportCount, Is.EqualTo(0));

            panel.ShowErrorAnalysisViewCommand.Execute(null);
            await WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);
            Assert.That(analytics.GetReportCount, Is.EqualTo(1));

            var syncs = panel.AttemptSyncCount;
            panel.RefreshNow();
            await WaitForAsync(() => panel.AttemptSyncCount > syncs);
            Assert.That(analytics.GetReportCount, Is.EqualTo(1));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task SwitchingToControlQuizWithNoAttempts_UnsticksErrorAnalysisLoading()
    {
        var withAttempts = QuizContentFixtures.SingleChoiceQuiz();
        var emptyQuiz = QuizContentFixtures.EmptyQuiz("Пустой") with { Code = "BBBB3C" };
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(withAttempts.Id, new QuizAnalyticsReport(
            withAttempts.Id,
            withAttempts.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    withAttempts.Questions[0].Id,
                    1,
                    withAttempts.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    1,
                    0,
                    0,
                    100)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(withAttempts.Code, QuizMode.Control);
        attempts.SetQuizMode(emptyQuiz.Code, QuizMode.Control);
        attempts.Seed(withAttempts.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => new FakeQuizService())
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .AddScoped<IQuizAnalyticsService>(_ => analytics)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, withAttempts));
            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.HasSubmittedAttempts);
            panel.ShowErrorAnalysisViewCommand.Execute(null);
            await WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);

            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, emptyQuiz));
            await WaitForAsync(() => panel.ErrorAnalysis.ShowEmptyState);

            Assert.That(panel.ErrorAnalysis.IsLoading, Is.False);
            Assert.That(panel.ErrorAnalysis.ShowLoading, Is.False);
            Assert.That(
                panel.ErrorAnalysis.EmptyMessage,
                Is.EqualTo(QuizErrorAnalysisViewModel.NoSubmittedAttemptsMessage));
            Assert.That(analytics.GetReportCount, Is.EqualTo(1));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task SwitchingToPracticeQuiz_ClearsErrorAnalysisLoading()
    {
        var withAttempts = QuizContentFixtures.SingleChoiceQuiz();
        var practiceQuiz = QuizContentFixtures.EmptyQuiz("Практика") with
        {
            Code = "DDDD5E",
            Mode = QuizMode.Practice
        };
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(withAttempts.Id, new QuizAnalyticsReport(
            withAttempts.Id,
            withAttempts.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    withAttempts.Questions[0].Id,
                    1,
                    withAttempts.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    1,
                    0,
                    0,
                    100)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(withAttempts.Code, QuizMode.Control);
        attempts.SetQuizMode(practiceQuiz.Code, QuizMode.Practice);
        attempts.Seed(withAttempts.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => new FakeQuizService())
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .AddScoped<IQuizAnalyticsService>(_ => analytics)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, withAttempts));
            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.HasSubmittedAttempts);
            panel.ShowErrorAnalysisViewCommand.Execute(null);
            await WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);

            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, practiceQuiz));
            await WaitForAsync(() =>
                panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage
                && panel.ErrorAnalysis.ShowEmptyState);

            Assert.That(panel.ErrorAnalysis.IsLoading, Is.False);
            Assert.That(panel.ErrorAnalysis.ShowLoading, Is.False);
            Assert.That(
                panel.ErrorAnalysis.EmptyMessage,
                Is.EqualTo(QuizErrorAnalysisViewModel.NoSubmittedAttemptsMessage));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task NotifyQuizContentChanged_ReloadsErrorAnalysisWhileAttemptsUnchanged()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(quiz.Id, new QuizAnalyticsReport(
            quiz.Id,
            quiz.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    quiz.Questions[0].Id,
                    1,
                    quiz.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    1,
                    0,
                    0,
                    100)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => new FakeQuizService())
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .AddScoped<IQuizAnalyticsService>(_ => analytics)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.HasSubmittedAttempts);
            panel.ShowErrorAnalysisViewCommand.Execute(null);
            await WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);
            Assert.That(analytics.GetReportCount, Is.EqualTo(1));

            panel.NotifyQuizContentChanged();
            await WaitForAsync(() => analytics.GetReportCount == 2);
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task OpenClassDiscussionCommand_ShowsNotifierErrorOnStudentsTab()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 1,
            Total: 1));

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => new FakeQuizService())
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        var notifier = new RecordingUserNotifier();
        shell.Notifier = notifier;
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.HasSubmittedAttempts);
            panel.BuildReviewUrlAsync = (_, _, _) =>
                throw new InvalidOperationException("порт занят");

            await panel.OpenClassDiscussionCommand.ExecuteAsync(null);

            Assert.That(panel.ShowErrorAnalysis, Is.False);
            Assert.That(notifier.Errors.Single(), Does.Contain("порт занят"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task DiscussQuestion_BuildsUrlWithQuestionAndHardestSort()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(quiz.Id, new QuizAnalyticsReport(
            quiz.Id,
            quiz.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    quiz.Questions[0].Id,
                    1,
                    quiz.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    0,
                    1,
                    0,
                    0)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 0,
            Total: 1));

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => new FakeQuizService())
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .AddScoped<IQuizAnalyticsService>(_ => analytics)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.HasSubmittedAttempts);
            panel.ShowErrorAnalysisViewCommand.Execute(null);
            await WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);
            panel.ErrorAnalysis.SortHardestFirst = true;

            Guid? capturedQuestion = null;
            var capturedHardest = false;
            string? launched = null;
            panel.BuildReviewUrlAsync = (_, question, hardest) =>
            {
                capturedQuestion = question;
                capturedHardest = hardest;
                return Task.FromResult($"http://127.0.0.1:9/review/{quiz.Id:D}?token=t&question={question:D}&sort=hardest");
            };
            panel.LaunchReviewUrlAsync = url =>
            {
                launched = url;
                return Task.CompletedTask;
            };

            panel.ErrorAnalysis.Questions[0].DiscussCommand.Execute(null);
            await WaitForAsync(() => launched is not null);

            Assert.That(capturedQuestion, Is.EqualTo(quiz.Questions[0].Id));
            Assert.That(capturedHardest, Is.True);
            Assert.That(launched, Does.Contain($"question={quiz.Questions[0].Id:D}"));
            Assert.That(launched, Does.Contain("sort=hardest"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    [Test]
    public async Task DiscussQuestion_LaunchFailure_KeepsLoadedErrorAnalysis()
    {
        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        var analytics = new FakeQuizAnalyticsService();
        analytics.Seed(quiz.Id, new QuizAnalyticsReport(
            quiz.Id,
            quiz.Title,
            1,
            QuizContentFixtures.CreatedAt,
            [
                new QuestionAnalytics(
                    quiz.Questions[0].Id,
                    1,
                    quiz.Questions[0].Prompt,
                    QuizTakingService.SingleChoiceType,
                    false,
                    1,
                    1,
                    0,
                    1,
                    0,
                    0)
            ]));
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, new QuizAttemptSummary(
            Guid.NewGuid(),
            "Ann",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(1),
            Correct: 0,
            Total: 1));

        await using var provider = new ServiceCollection()
            .AddScoped<IQuizService>(_ => new FakeQuizService())
            .AddScoped<IQuizAttemptService>(_ => attempts)
            .AddScoped<IQuizAnalyticsService>(_ => analytics)
            .BuildServiceProvider();

        var shell = new MainViewModel();
        var notifier = new RecordingUserNotifier();
        shell.Notifier = notifier;
        shell.AttachServicesForTests(provider);
        var workspace = new QuizWorkspaceViewModel(shell);
        try
        {
            workspace.AttachEditorForTests(new QuizEditorViewModel(shell, workspace, quiz));
            var panel = workspace.AttemptsPanel;
            await WaitForAsync(() => panel.HasSubmittedAttempts);
            panel.ShowErrorAnalysisViewCommand.Execute(null);
            await WaitForAsync(() => panel.ErrorAnalysis.HasQuestions);

            panel.BuildReviewUrlAsync = (_, _, _) =>
                Task.FromResult($"http://127.0.0.1:9/review/{quiz.Id:D}?token=t");
            panel.LaunchReviewUrlAsync = _ => throw new InvalidOperationException("браузер недоступен");
            panel.ErrorAnalysis.Questions[0].DiscussCommand.Execute(null);
            await WaitForAsync(() => notifier.Errors.Any());

            Assert.That(panel.ErrorAnalysis.HasQuestions, Is.True);
            Assert.That(panel.ErrorAnalysis.HasError, Is.False);
            Assert.That(panel.ErrorAnalysis.Questions, Has.Count.EqualTo(1));
            Assert.That(notifier.Errors.Single(), Does.Contain("браузер недоступен"));
        }
        finally
        {
            workspace.AttemptsPanel.Dispose();
        }
    }

    private static void SilenceAnswersWindow(QuizAttemptsPanelViewModel panel)
    {
        panel.ShowAnswers = _ => { };
        panel.ActivateAnswers = () => { };
        panel.CloseAnswers = () => { };
    }

    private static QuizAttemptSummary ScoredOpened(string fullName) =>
        new(
            Guid.NewGuid(),
            fullName,
            QuizAttemptStatus.Opened,
            QuizContentFixtures.CreatedAt,
            SubmittedAt: null,
            Correct: 0,
            Total: 1,
            ProgressUpdatedAt: QuizContentFixtures.CreatedAt.AddMinutes(1));

    private static void SeedOpenedDetail(
        FakeQuizAttemptService attempts,
        Guid attemptId,
        string answerText = "Paris")
    {
        var (answersJson, gradeJson, snapshotJson) = CreateDetailJson(Guid.NewGuid(), answerText);
        attempts.SeedDetail(
            attemptId,
            new QuizAttemptDetail(attemptId, answersJson, gradeJson, snapshotJson));
    }

    private static (string AnswersJson, string GradeJson, string SnapshotJson) CreateDetailJson(
        Guid questionId,
        string answerText = "Paris",
        bool isCorrect = true)
    {
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Detail quiz",
            "AAAA2B",
            [
                new QuizSnapshotQuestion(
                    questionId,
                    "Capital?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, answerText)]);
        var grade = new QuizGrade(isCorrect ? 1 : 0, 1, [new QuestionGrade(questionId, isCorrect)]);
        return (
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot));
    }

    private static async Task WaitForAsync(Func<bool> condition, int timeoutMs = 2000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail("Timed out waiting for attempts panel to update.");
    }
}
