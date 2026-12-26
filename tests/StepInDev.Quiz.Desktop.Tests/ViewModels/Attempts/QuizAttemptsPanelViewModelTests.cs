using Avalonia.Controls.Notifications;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptsPanelViewModelTests
{
    [Test]
    public void TabHeader_ReflectsAttemptCount()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var panel = host.Workspace.AttemptsPanel;

        Assert.That(panel.TabHeader, Is.EqualTo("Результаты"));

        panel.Attempts.Add(AttemptsPanelTestHost.CreateRow("Alice"));
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));

        panel.Attempts.Add(AttemptsPanelTestHost.CreateRow("Bob"));
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (2)"));

        panel.Attempts.Clear();
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты"));
    }

    [Test]
    public void SwitchingEditor_ClearsStaleAttemptsAndRaisesTabHeaderChanged()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("A"));
        var panel = host.Workspace.AttemptsPanel;
        panel.Attempts.Add(AttemptsPanelTestHost.CreateRow("Alice"));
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quizA);

        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1 && panel.Attempts[0].FullName == "Alice");

        host.Attach(quizB);

        // Fake attempt I/O completes synchronously, so the new quiz can already be loaded
        // before the next await — the important part is we do not wait for the 2s poll.
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1 && panel.Attempts[0].FullName == "Bob");
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        var row = panel.Attempts[0];

        var syncsBefore = panel.AttemptSyncCount;
        panel.NotifySelectedEditorChanged();
        await AttemptsPanelTestHost.WaitForAsync(() => panel.AttemptSyncCount > syncsBefore);

        Assert.That(panel.Attempts[0], Is.SameAs(row));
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 2);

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
        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.AttemptSyncCount > syncsBefore
            && panel.Attempts.Any(row => row.Id == aliceId && row.ScoreText == "9 из 12"));

        Assert.That(panel.Attempts.Single(row => row.Id == bobId), Is.SameAs(bobRow));
        Assert.That(panel.Attempts.Single(row => row.Id == aliceId), Is.Not.SameAs(aliceRow));
        Assert.That(panel.Attempts.Single(row => row.Id == aliceId).PercentageText, Is.EqualTo("75%"));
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);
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
        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.AttemptSyncCount > syncsBefore
            && panel.Attempts.Count == 1
            && panel.Attempts[0].ScoreText == "1 из 5");

        var updated = panel.Attempts[0];
        Assert.That(updated, Is.SameAs(aliceRow));
        Assert.That(updated.Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(updated.CanViewAnswers, Is.True);
        Assert.That(updated.StatusText, Is.EqualTo("В процессе"));
        Assert.That(updated.FocusLossText, Is.EqualTo("3"));
        Assert.That(updated.ClientComputerText, Is.EqualTo("10.0.0.8"));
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        var panel = host.Panel;
        host.Attach(quizA);
        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

        host.Attach(quizB);
        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

        Assert.That(panel.Attempts, Is.Empty);
        Assert.That(panel.HasAttempts, Is.False);
        Assert.That(
            panel.EmptyMessage,
            Is.EqualTo(QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage));
        Assert.That(panel.EmptyMessage, Is.Not.EqualTo("Пока нет попыток."));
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        var panel = host.Panel;
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        attempts.SetQuizMode(quiz.Code, QuizMode.Practice);
        panel.NotifySelectedEditorChanged();

        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.Attempts.Count == 0
            && panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

        Assert.That(panel.HasAttempts, Is.False);
        Assert.That(
            panel.EmptyMessage,
            Is.EqualTo(QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage));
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        var panel = host.Panel;
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        attempts.SetQuizMode(quiz.Code, QuizMode.Practice);
        panel.RefreshNow();

        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.Attempts.Count == 0
            && panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

        Assert.That(panel.HasAttempts, Is.False);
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        var panel = host.Panel;
        var editor = host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        editor.SetModeCommand.Execute(QuizMode.Practice);
        await editor.SaveQuietAsync();

        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.Attempts.Count == 0
            && panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

        Assert.That(quizService.LastSaved?.Mode, Is.EqualTo(QuizMode.Practice));
        Assert.That(panel.HasAttempts, Is.False);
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        var panel = host.Panel;
        panel.ConfirmAsync = (_, _) => Task.FromResult(true);
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 2);

        var aliceRow = panel.Attempts.Single(row => row.Id == alice.Id);
        await panel.DeleteAttemptCommand.ExecuteAsync(aliceRow);

        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.Attempts.Count == 1 && panel.Attempts[0].Id == bob.Id);
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        var panel = host.Panel;
        panel.ConfirmAsync = (_, _) => Task.FromResult(false);
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        await panel.DeleteAttemptCommand.ExecuteAsync(panel.Attempts[0]);

        Assert.That(panel.Attempts, Has.Count.EqualTo(1));
        Assert.That(panel.Attempts[0].Id, Is.EqualTo(alice.Id));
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        var panel = host.Panel;
        panel.ConfirmAsync = (_, _) => Task.FromResult(true);
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 2);
        Assert.That(panel.ClearAttemptsCommand.CanExecute(null), Is.True);

        await panel.ClearAttemptsCommand.ExecuteAsync(null);

        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 0);
        Assert.That(panel.HasAttempts, Is.False);
        Assert.That(panel.ClearAttemptsCommand.CanExecute(null), Is.False);
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты"));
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        var panel = host.Panel;
        panel.ConfirmAsync = (_, _) => Task.FromResult(false);
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 2);

        await panel.ClearAttemptsCommand.ExecuteAsync(null);

        Assert.That(panel.Attempts, Has.Count.EqualTo(2));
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

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        var panel = host.Panel;
        host.Attach(quizA);

        // Give the blocked list call a moment to start for quiz A.
        await Task.Delay(50);

        host.Attach(quizB);
        Assert.That(panel.Attempts, Is.Empty);

        listGate.SetResult();

        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1 && panel.Attempts[0].FullName == "Bob");
        Assert.That(panel.Attempts.Select(row => row.FullName), Does.Not.Contain("Alice"));
        Assert.That(panel.TabHeader, Is.EqualTo("Результаты (1)"));
    }

    [Test]
    public async Task DeleteAttemptCommand_WhenServiceThrows_ShowsErrorToastAndPreservesEmptyMessage()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = FakeQuizAttemptService.Summary("Alice");
        var attempts = new FakeQuizAttemptService
        {
            DeleteAttemptException = new IOException("База занята.")
        };
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);
        var panel = host.Panel;
        panel.ConfirmAsync = (_, _) => Task.FromResult(true);
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        await panel.DeleteAttemptCommand.ExecuteAsync(panel.Attempts[0]);

        Assert.Multiple(() =>
        {
            Assert.That(host.Notifier.Notifications, Has.Count.EqualTo(1));
            Assert.That(host.Notifier.Notifications[0].Type, Is.EqualTo(NotificationType.Error));
            Assert.That(host.Notifier.Notifications[0].Message, Does.Contain("Не удалось удалить результат"));
            Assert.That(host.Notifier.Notifications[0].Message, Does.Contain("База занята."));
            Assert.That(panel.EmptyMessage, Does.Not.Contain("База занята."));
        });
    }

    [Test]
    public async Task ClearAttemptsCommand_WhenServiceThrows_ShowsErrorToastAndPreservesEmptyMessage()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var attempts = new FakeQuizAttemptService
        {
            DeleteByQuizIdException = new IOException("Диск недоступен.")
        };
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, FakeQuizAttemptService.Summary("Alice"));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);
        var panel = host.Panel;
        panel.ConfirmAsync = (_, _) => Task.FromResult(true);
        host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        await panel.ClearAttemptsCommand.ExecuteAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(host.Notifier.Notifications, Has.Count.EqualTo(1));
            Assert.That(host.Notifier.Notifications[0].Type, Is.EqualTo(NotificationType.Error));
            Assert.That(host.Notifier.Notifications[0].Message, Does.Contain("Не удалось очистить результаты"));
            Assert.That(host.Notifier.Notifications[0].Message, Does.Contain("Диск недоступен."));
            Assert.That(panel.EmptyMessage, Does.Not.Contain("Диск недоступен."));
        });
    }
}
