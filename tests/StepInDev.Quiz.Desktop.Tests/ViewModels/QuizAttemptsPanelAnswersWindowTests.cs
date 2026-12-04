using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptsPanelAnswersWindowTests
{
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
        var (firstAnswers, firstGrade, snapshotJson) = AttemptsPanelTestHost.CreateDetailJson(questionId, "Paris", isCorrect: false);
        attempts.SeedDetail(
            aliceId,
            new QuizAttemptDetail(aliceId, firstAnswers, firstGrade, snapshotJson));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        AttemptsPanelTestHost.SilenceAnswersWindow(panel);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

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
        await AttemptsPanelTestHost.WaitForAsync(() =>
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
        var (openedAnswers, openedGrade, snapshotJson) = AttemptsPanelTestHost.CreateDetailJson(questionId, "Lyon", isCorrect: false);
        attempts.SeedDetail(
            aliceId,
            new QuizAttemptDetail(aliceId, openedAnswers, openedGrade, snapshotJson));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        AttemptsPanelTestHost.SilenceAnswersWindow(panel);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
        var window = panel.OpenAnswersViewModel;
        Assert.That(window, Is.Not.Null);
        Assert.That(window!.Items[0].AnswerText, Is.EqualTo("Lyon"));

        var (submittedAnswers, submittedGrade, _) = AttemptsPanelTestHost.CreateDetailJson(questionId, "Paris", isCorrect: true);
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
        await AttemptsPanelTestHost.WaitForAsync(() =>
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
        await AttemptsPanelTestHost.WaitForAsync(() => panel.AttemptSyncCount > syncsBefore);
        Assert.That(window.IsStale, Is.False);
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
        var (answersJson, gradeJson, snapshotJson) = AttemptsPanelTestHost.CreateDetailJson(questionId);
        attempts.SeedDetail(
            aliceId,
            new QuizAttemptDetail(aliceId, answersJson, gradeJson, snapshotJson));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        AttemptsPanelTestHost.SilenceAnswersWindow(panel);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
        var window = panel.OpenAnswersViewModel;
        Assert.That(window, Is.Not.Null);

        attempts.Seed(quiz.Id);
        var syncsBefore = panel.AttemptSyncCount;
        panel.NotifySelectedEditorChanged();
        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.AttemptSyncCount > syncsBefore
            && panel.OpenAnswersViewModel is { IsDeleted: true });

        Assert.That(window!.StaleMessage, Is.EqualTo("Результат удалён."));
        Assert.That(window.CanRefresh, Is.False);
        Assert.That(window.RefreshCommand.CanExecute(null), Is.False);
        Assert.That(window.Items[0].AnswerText, Is.EqualTo("Paris"));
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
        var (answersJson, gradeJson, snapshotJson) = AttemptsPanelTestHost.CreateDetailJson(questionId);
        attempts.SeedDetail(
            aliceId,
            new QuizAttemptDetail(aliceId, answersJson, gradeJson, snapshotJson));

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        AttemptsPanelTestHost.SilenceAnswersWindow(panel);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
        var window = panel.OpenAnswersViewModel;
        Assert.That(window, Is.Not.Null);
        Assert.That(window!.Status, Is.EqualTo(QuizAttemptStatus.Submitted));

        attempts.Seed(quiz.Id);
        var syncsBefore = panel.AttemptSyncCount;
        panel.NotifySelectedEditorChanged();
        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.AttemptSyncCount > syncsBefore
            && panel.OpenAnswersViewModel is { IsDeleted: true });

        Assert.That(window.StaleMessage, Is.EqualTo("Результат удалён."));
        Assert.That(window.CanRefresh, Is.False);
        Assert.That(window.RefreshCommand.CanExecute(null), Is.False);
        Assert.That(window.Items[0].AnswerText, Is.EqualTo("Paris"));
    }

    [Test]
    public async Task OpenAnswers_ShowsLoadingWindowBeforeGetDetailReturns()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        var shown = 0;
        panel.ShowAnswers = vm =>
        {
            shown++;
            Assert.That(vm.ShowLoading, Is.True);
            Assert.That(vm.Items, Is.Empty);
        };
        panel.ActivateAnswers = () => { };
        panel.CloseAnswers = () => { };
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        attempts.DetailDelay = gate.Task;
        var openTask = panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
        await AttemptsPanelTestHost.WaitForAsync(() => shown == 1 && panel.OpenAnswersViewModel is { ShowLoading: true });

        gate.TrySetResult();
        await openTask;

        Assert.That(shown, Is.EqualTo(1));
        Assert.That(panel.OpenAnswersViewModel!.ShowLoading, Is.False);
        Assert.That(panel.OpenAnswersViewModel.Items, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task OpenAnswers_OpenBWhileAliceLoading_ShowsBobLoadingImmediately()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var bob = AttemptsPanelTestHost.ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id, "Paris");
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        var shown = new List<Guid>();
        panel.ShowAnswers = vm => shown.Add(vm.AttemptId);
        panel.ActivateAnswers = () => { };
        panel.CloseAnswers = () => { };
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 2);

        var aliceRow = panel.Attempts.Single(row => row.FullName == "Alice");
        var bobRow = panel.Attempts.Single(row => row.FullName == "Bob");
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        attempts.DetailDelay = gate.Task;

        var aliceTask = panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
        await AttemptsPanelTestHost.WaitForAsync(() =>
            shown.Count == 1
            && panel.OpenAnswersViewModel is { ShowLoading: true });

        var bobTask = panel.OpenAnswersCommand.ExecuteAsync(bobRow);
        await aliceTask;
        await AttemptsPanelTestHost.WaitForAsync(() =>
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

    [Test]
    public async Task OpenAnswers_OpenBWhileAliceLoading_ClickAlice_RetriesAlice()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var bob = AttemptsPanelTestHost.ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id, "Paris");
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        AttemptsPanelTestHost.SilenceAnswersWindow(panel);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 2);

        var aliceRow = panel.Attempts.Single(row => row.FullName == "Alice");
        var bobRow = panel.Attempts.Single(row => row.FullName == "Bob");
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        attempts.DetailDelay = gate.Task;

        var aliceTask = panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.OpenAnswersViewModel is { AttemptId: var id } && id == alice.Id);
        var bobTask = panel.OpenAnswersCommand.ExecuteAsync(bobRow);
        await aliceTask;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.OpenAnswersViewModel is { AttemptId: var id } && id == bob.Id);

        var aliceRetry = panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
        await AttemptsPanelTestHost.WaitForAsync(() => attempts.DetailCallCount >= 3);
        gate.TrySetResult();
        await aliceRetry;
        await bobTask;

        Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(alice.Id));
        Assert.That(panel.OpenAnswersViewModel.HasError, Is.False);
        Assert.That(panel.OpenAnswersViewModel.Items[0].AnswerText, Is.EqualTo("Paris"));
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
        var (answersJson, gradeJson, snapshotJson) = AttemptsPanelTestHost.CreateDetailJson(questionId);
        attempts.SeedDetail(
            alice.Id,
            new QuizAttemptDetail(alice.Id, answersJson, gradeJson, snapshotJson));

        var quizService = new FakeQuizService();
        quizService.Seed(quizA);
        quizService.Seed(quizB);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quizA);
        var panel = host.Panel;
        var closed = false;
        panel.ShowAnswers = _ => { };
        panel.CloseAnswers = () => closed = true;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
        Assert.That(panel.OpenAnswersViewModel, Is.Not.Null);

        host.Attach(quizB);
        await AttemptsPanelTestHost.WaitForAsync(() => closed && panel.OpenAnswersViewModel is null);
        Assert.That(closed, Is.True);
    }

    [Test]
    public async Task OpenAnswers_WindowOpenForA_OpenB_ReplacesSnapshot()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var bob = AttemptsPanelTestHost.ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id, "Paris");
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        var shown = new List<Guid>();
        panel.ShowAnswers = vm => shown.Add(vm.AttemptId);
        panel.ActivateAnswers = () => { };
        panel.CloseAnswers = () => { };
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 2);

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

    [Test]
    public async Task OpenAnswers_SameStudentWhileOpen_ActivatesWithoutReload()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        var activated = 0;
        panel.ShowAnswers = _ => { };
        panel.ActivateAnswers = () => activated++;
        panel.CloseAnswers = () => { };
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        var aliceRow = panel.Attempts[0];
        await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
        Assert.That(attempts.DetailCallCount, Is.EqualTo(1));
        Assert.That(activated, Is.EqualTo(0));

        await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
        Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(alice.Id));
        Assert.That(attempts.DetailCallCount, Is.EqualTo(1));
        Assert.That(activated, Is.EqualTo(1));
    }

    [Test]
    public async Task OpenAnswers_CloseDuringInFlightOpen_DoesNotReshowAfterLoad()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        var shown = 0;
        panel.ShowAnswers = _ => shown++;
        panel.ActivateAnswers = () => { };
        panel.CloseAnswers = () => { };
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        attempts.DetailDelay = gate.Task;
        var openTask = panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
        await AttemptsPanelTestHost.WaitForAsync(() =>
            attempts.DetailCallCount >= 1
            && panel.OpenAnswersViewModel is { ShowLoading: true });

        panel.NotifyAnswersWindowClosed();
        gate.TrySetResult();
        await openTask;

        Assert.That(shown, Is.EqualTo(1));
        Assert.That(panel.OpenAnswersViewModel, Is.Null);
    }

    [Test]
    public async Task OpenAnswers_OpenBThenClose_DoesNotReshowAfterLoad()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var bob = AttemptsPanelTestHost.ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id, "Paris");
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        var shown = new List<Guid>();
        panel.ShowAnswers = vm => shown.Add(vm.AttemptId);
        panel.ActivateAnswers = () => { };
        panel.CloseAnswers = () => { };
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 2);

        var aliceRow = panel.Attempts.Single(row => row.FullName == "Alice");
        var bobRow = panel.Attempts.Single(row => row.FullName == "Bob");
        await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
        Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(alice.Id));

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        attempts.DetailDelay = gate.Task;
        var bobTask = panel.OpenAnswersCommand.ExecuteAsync(bobRow);
        await AttemptsPanelTestHost.WaitForAsync(() => attempts.DetailCallCount >= 2);

        panel.NotifyAnswersWindowClosed();
        gate.TrySetResult();
        await bobTask;

        Assert.That(shown, Is.EqualTo(new[] { alice.Id, bob.Id }));
        Assert.That(panel.OpenAnswersViewModel, Is.Null);
    }

    [Test]
    public async Task OpenAnswers_OpenBThenClickA_ReloadsAlice()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var bob = AttemptsPanelTestHost.ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id, "Paris");
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        var shown = new List<Guid>();
        panel.ShowAnswers = vm => shown.Add(vm.AttemptId);
        panel.ActivateAnswers = () => { };
        panel.CloseAnswers = () => { };
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 2);

        var aliceRow = panel.Attempts.Single(row => row.FullName == "Alice");
        var bobRow = panel.Attempts.Single(row => row.FullName == "Bob");
        await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        attempts.DetailDelay = gate.Task;
        var bobTask = panel.OpenAnswersCommand.ExecuteAsync(bobRow);
        await AttemptsPanelTestHost.WaitForAsync(() =>
            attempts.DetailCallCount >= 2
            && panel.OpenAnswersViewModel is { AttemptId: var id }
            && id == bob.Id);

        var aliceRetry = panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
        await AttemptsPanelTestHost.WaitForAsync(() => attempts.DetailCallCount >= 3);
        gate.TrySetResult();
        await aliceRetry;
        await bobTask;

        Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(alice.Id));
        Assert.That(panel.OpenAnswersViewModel.Items[0].AnswerText, Is.EqualTo("Paris"));
        Assert.That(shown, Is.EqualTo(new[] { alice.Id, bob.Id, alice.Id }));
        Assert.That(attempts.DetailCallCount, Is.EqualTo(3));
    }

    [Test]
    public async Task OpenAnswers_OpenBWhileAliceRefreshInFlight_CancelsAliceGetDetail()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var bob = AttemptsPanelTestHost.ScoredOpened("Bob");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice, bob);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id, "Paris");
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, bob.Id, "Lyon");

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        AttemptsPanelTestHost.SilenceAnswersWindow(panel);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 2);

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
        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.AttemptSyncCount > syncsBefore
            && aliceWindow is { CanRefresh: true });

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        attempts.DetailDelay = gate.Task;
        var refresh = aliceWindow!.RefreshCommand.ExecuteAsync(null);
        await AttemptsPanelTestHost.WaitForAsync(() => attempts.DetailCallCount >= 2 && aliceWindow.IsLoading);

        var bobTask = panel.OpenAnswersCommand.ExecuteAsync(bobRow);
        await AttemptsPanelTestHost.WaitForAsync(() => !aliceWindow.IsLoading);
        await refresh;

        Assert.That(aliceWindow.Items[0].AnswerText, Is.EqualTo("Paris"));
        Assert.That(panel.OpenAnswersViewModel!.AttemptId, Is.EqualTo(bob.Id));
        Assert.That(panel.OpenAnswersViewModel.ShowLoading, Is.True);

        gate.TrySetResult();
        await bobTask;
        Assert.That(panel.OpenAnswersViewModel.Items[0].AnswerText, Is.EqualTo("Lyon"));
    }

    [Test]
    public async Task OpenAnswers_FailedGetDetail_RetryFromSameRow()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        AttemptsPanelTestHost.SilenceAnswersWindow(panel);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        var aliceRow = panel.Attempts[0];
        await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);
        var failed = panel.OpenAnswersViewModel;
        Assert.That(failed, Is.Not.Null);
        Assert.That(failed!.HasError, Is.True);
        Assert.That(failed.ErrorText, Is.EqualTo("Не удалось загрузить ответы."));
        Assert.That(failed.RefreshCommand.CanExecute(null), Is.True);
        Assert.That(attempts.DetailCallCount, Is.EqualTo(1));

        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id, "Paris");
        await panel.OpenAnswersCommand.ExecuteAsync(aliceRow);

        Assert.That(panel.OpenAnswersViewModel, Is.Not.Null);
        Assert.That(panel.OpenAnswersViewModel!.HasError, Is.False);
        Assert.That(panel.OpenAnswersViewModel.Items[0].AnswerText, Is.EqualTo("Paris"));
        Assert.That(attempts.DetailCallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task OpenAnswers_FailedGetDetail_RetryFromRefresh()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        AttemptsPanelTestHost.SilenceAnswersWindow(panel);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
        var window = panel.OpenAnswersViewModel;
        Assert.That(window!.HasError, Is.True);
        Assert.That(window.ShowLoading, Is.False);

        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id, "Paris");
        await window.RefreshCommand.ExecuteAsync(null);

        Assert.That(window.HasError, Is.False);
        Assert.That(window.Items[0].AnswerText, Is.EqualTo("Paris"));
        Assert.That(attempts.DetailCallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task OpenAnswers_DisposeDuringLoad_CompletesWithoutThrow()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);
        host.Attach(quiz);
        var panel = host.Panel;
        AttemptsPanelTestHost.SilenceAnswersWindow(panel);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        attempts.DetailDelay = gate.Task;
        try
        {
            var openTask = panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
            await AttemptsPanelTestHost.WaitForAsync(() => attempts.DetailCallCount >= 1);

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
    public async Task SavingQuizPracticeMode_WhileAnswersOpen_ClosesWindow()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);
        attempts.QuizService = quizService;

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        var panel = host.Panel;
        var closed = false;
        panel.ShowAnswers = _ => { };
        panel.CloseAnswers = () => closed = true;
        var editor = host.Attach(quiz);
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
        Assert.That(panel.OpenAnswersViewModel, Is.Not.Null);

        editor.SetModeCommand.Execute(QuizMode.Practice);
        await editor.SaveQuietAsync();

        await AttemptsPanelTestHost.WaitForAsync(() =>
            closed
            && panel.OpenAnswersViewModel is null
            && panel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

        Assert.That(closed, Is.True);
        Assert.That(panel.OpenAnswersViewModel, Is.Null);
    }

    [Test]
    public async Task ClearAttemptsCommand_WhileAnswersOpen_ShowsDeletedBanner()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("A");
        var alice = AttemptsPanelTestHost.ScoredOpened("Alice");
        var attempts = new FakeQuizAttemptService();
        attempts.SetQuizMode(quiz.Code, QuizMode.Control);
        attempts.Seed(quiz.Id, alice);
        AttemptsPanelTestHost.SeedOpenedDetail(attempts, alice.Id);

        var quizService = new FakeQuizService();
        quizService.Seed(quiz);

        await using var host = new AttemptsPanelTestHost(quizzes: quizService, attempts: attempts);

        host.Attach(quiz);
        var panel = host.Panel;
        panel.ConfirmAsync = (_, _) => Task.FromResult(true);
        var closed = false;
        panel.ShowAnswers = _ => { };
        panel.CloseAnswers = () => closed = true;
        await AttemptsPanelTestHost.WaitForAsync(() => panel.Attempts.Count == 1);

        await panel.OpenAnswersCommand.ExecuteAsync(panel.Attempts[0]);
        var window = panel.OpenAnswersViewModel;
        Assert.That(window, Is.Not.Null);

        await panel.ClearAttemptsCommand.ExecuteAsync(null);
        await AttemptsPanelTestHost.WaitForAsync(() =>
            panel.Attempts.Count == 0
            && panel.OpenAnswersViewModel is { IsDeleted: true });

        Assert.That(closed, Is.False);
        Assert.That(window!.StaleMessage, Is.EqualTo("Результат удалён."));
        Assert.That(window.RefreshCommand.CanExecute(null), Is.False);
        Assert.That(panel.OpenAnswersViewModel, Is.SameAs(window));
    }
}
