using System.Globalization;
using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptAnswersViewModelTests
{
    [Test]
    public async Task NotifyListRevision_DeleteAfterSubmittedLoad_ShowsDeletedBanner()
    {
        var (vm, _) = await LoadSubmittedAsync();

        vm.NotifyListRevision(null);

        Assert.That(vm.IsDeleted, Is.True);
        Assert.That(vm.StaleMessage, Is.EqualTo("Результат удалён."));
        Assert.That(vm.CanRefresh, Is.False);
        Assert.That(vm.RefreshCommand.CanExecute(null), Is.False);
        Assert.That(vm.Items[0].AnswerText, Is.EqualTo("Paris"));
    }

    [Test]
    public async Task LoadSnapshotAsync_DeleteDuringLoad_KeepsDeletedBanner()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var summary = OpenedSummary();
        var vm = new QuizAttemptAnswersViewModel(
            summary.Id,
            summary.FullName,
            summary.Status,
            summary.Correct,
            summary.Total,
            summary.ProgressUpdatedAt,
            async (id, ct) =>
            {
                await gate.Task.WaitAsync(ct);
                return Detail(id, "Paris");
            });

        var load = vm.LoadSnapshotAsync();
        await WaitForAsync(() => vm.IsLoading);
        vm.NotifyListRevision(null);
        gate.TrySetResult();
        await load;

        Assert.That(vm.IsDeleted, Is.True);
        Assert.That(vm.IsStale, Is.True);
        Assert.That(vm.StaleMessage, Is.EqualTo("Результат удалён."));
        Assert.That(vm.RefreshCommand.CanExecute(null), Is.False);
        Assert.That(vm.Items[0].AnswerText, Is.EqualTo("Paris"));
    }

    [Test]
    public async Task LoadSnapshotAsync_CancelWhileEmpty_KeepsLoading()
    {
        using var cts = new CancellationTokenSource();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var summary = OpenedSummary();
        var vm = new QuizAttemptAnswersViewModel(
            summary.Id,
            summary.FullName,
            summary.Status,
            summary.Correct,
            summary.Total,
            summary.ProgressUpdatedAt,
            async (id, ct) =>
            {
                await gate.Task.WaitAsync(ct);
                return Detail(id, "Paris");
            },
            cancellationToken: cts.Token);

        var load = vm.LoadSnapshotAsync();
        await WaitForAsync(() => vm.IsLoading);
        await cts.CancelAsync();
        await load;

        Assert.That(vm.ShowLoading, Is.True);
        Assert.That(vm.Items, Is.Empty);
        Assert.That(vm.HasError, Is.False);
    }

    [Test]
    public async Task LoadSnapshotAsync_NewerRevisionDuringRefresh_KeepsUpdatedBanner()
    {
        var opened = QuizContentFixtures.CreatedAt;
        var firstRevision = opened.AddMinutes(1);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var delayNext = false;
        var (vm, summary) = await LoadOpenedAsync(
            async (id, ct) =>
            {
                if (delayNext)
                {
                    await gate.Task.WaitAsync(ct);
                }

                return Detail(id, "Paris");
            },
            opened,
            firstRevision);

        delayNext = true;
        vm.NotifyListRevision(summary with { ProgressUpdatedAt = firstRevision.AddMinutes(1) });
        var refresh = vm.RefreshCommand.ExecuteAsync(null);
        await WaitForAsync(() => vm.IsLoading);
        vm.NotifyListRevision(summary with { ProgressUpdatedAt = firstRevision.AddMinutes(2) });
        gate.TrySetResult();
        await refresh;

        Assert.That(vm.IsStale, Is.True);
        Assert.That(vm.StaleMessage, Is.EqualTo("Ученик обновил ответы."));
        Assert.That(vm.CanRefresh, Is.True);
        Assert.That(vm.ScoreText, Is.EqualTo("1 из 1"));
    }

    [Test]
    public async Task NotifyListRevision_RecreateAfterDelete_EnablesRefresh()
    {
        var (vm, summary) = await LoadOpenedAsync();
        vm.NotifyListRevision(null);
        Assert.That(vm.IsDeleted, Is.True);

        var submitted = summary with
        {
            Status = QuizAttemptStatus.Submitted,
            SubmittedAt = summary.OpenedAt.AddMinutes(5),
            Correct = 1,
            Total = 1,
            ProgressUpdatedAt = summary.OpenedAt.AddMinutes(5)
        };
        vm.NotifyListRevision(submitted);

        Assert.That(vm.IsDeleted, Is.False);
        Assert.That(vm.StaleMessage, Is.EqualTo("Попытка отправлена."));
        Assert.That(vm.CanRefresh, Is.True);
        Assert.That(vm.RefreshCommand.CanExecute(null), Is.True);

        await vm.RefreshCommand.ExecuteAsync(null);
        Assert.That(vm.IsStale, Is.False);
        Assert.That(vm.Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(vm.ScoreText, Is.EqualTo("0 из 1"));
        vm.NotifyListRevision(submitted with { ProgressUpdatedAt = submitted.OpenedAt.AddMinutes(6) });
        Assert.That(vm.IsStale, Is.False);
    }

    [Test]
    public async Task NotifyListRevision_RecreateAfterSubmittedDelete_EnablesRefresh()
    {
        var (vm, summary) = await LoadSubmittedAsync();
        vm.NotifyListRevision(null);
        Assert.That(vm.IsDeleted, Is.True);

        var recreated = summary with { ProgressUpdatedAt = summary.OpenedAt.AddMinutes(6) };
        vm.NotifyListRevision(recreated);

        Assert.That(vm.IsDeleted, Is.False);
        Assert.That(vm.StaleMessage, Is.EqualTo("Попытка отправлена."));
        Assert.That(vm.RefreshCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task RefreshAsync_FailedLoad_DoesNotApplyPendingHeader()
    {
        var calls = 0;
        var (vm, summary) = await LoadOpenedAsync((id, _) =>
        {
            calls++;
            if (calls > 1)
            {
                return Task.FromException<QuizAttemptDetail>(new InvalidOperationException("boom"));
            }

            return Task.FromResult(Detail(id, "Lyon", isCorrect: false));
        });

        var submitted = summary with
        {
            Status = QuizAttemptStatus.Submitted,
            SubmittedAt = summary.OpenedAt.AddMinutes(5),
            Correct = 1,
            Total = 1,
            ProgressUpdatedAt = summary.OpenedAt.AddMinutes(5)
        };
        vm.NotifyListRevision(submitted);
        Assert.That(vm.ScoreText, Is.EqualTo("0 из 1"));
        Assert.That(vm.StatusText, Is.EqualTo("В процессе"));

        await vm.RefreshCommand.ExecuteAsync(null);

        Assert.That(vm.HasError, Is.True);
        Assert.That(vm.ShowErrorRetry, Is.False);
        Assert.That(vm.CanRefresh, Is.True);
        Assert.That(vm.ScoreText, Is.EqualTo("0 из 1"));
        Assert.That(vm.StatusText, Is.EqualTo("В процессе"));
        Assert.That(vm.StaleMessage, Is.EqualTo("Попытка отправлена."));
        Assert.That(vm.Items[0].AnswerText, Is.EqualTo("Lyon"));
    }

    [Test]
    public async Task LoadSnapshotAsync_HeaderScoreFollowsGradeNotListRow()
    {
        var opened = QuizContentFixtures.CreatedAt;
        var summary = new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Opened,
            opened,
            SubmittedAt: null,
            Correct: 0,
            Total: 1,
            ProgressUpdatedAt: opened.AddMinutes(1));
        var vm = new QuizAttemptAnswersViewModel(
            summary.Id,
            summary.FullName,
            summary.Status,
            summary.Correct,
            summary.Total,
            summary.ProgressUpdatedAt,
            (id, _) => Task.FromResult(Detail(id, "Paris", isCorrect: true)));

        Assert.That(vm.ScoreText, Is.EqualTo("0 из 1"));
        await vm.LoadSnapshotAsync();

        Assert.That(vm.ScoreText, Is.EqualTo("1 из 1"));
        Assert.That(vm.StatusText, Is.EqualTo("В процессе"));
        Assert.That(vm.IsSubmitted, Is.False);
        var expectedStamp = summary.ProgressUpdatedAt!.Value
            .ToLocalTime()
            .ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);
        Assert.That(
            vm.SnapshotTimeText,
            Is.EqualTo($"Получено: {expectedStamp}"));
        Assert.That(vm.IsStale, Is.False);
        Assert.That(vm.Items[0].Verdict, Is.EqualTo("верно"));
    }

    [Test]
    public async Task LoadSnapshotAsync_SubmittedHeaderShowsCompletedStatus()
    {
        var (vm, summary) = await LoadSubmittedAsync();

        Assert.That(vm.StatusText, Is.EqualTo("Завершено"));
        Assert.That(vm.IsSubmitted, Is.True);
        var expectedStamp = summary.ProgressUpdatedAt!.Value
            .ToLocalTime()
            .ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);
        Assert.That(
            vm.SnapshotTimeText,
            Is.EqualTo($"Получено: {expectedStamp}"));
    }

    [Test]
    public async Task StatusPill_OpenedWithQuestionProgress_ShowsFractionAndRefreshUpdates()
    {
        var opened = QuizContentFixtures.CreatedAt;
        var summary = new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Opened,
            opened,
            SubmittedAt: null,
            Correct: 0,
            Total: 12,
            ProgressUpdatedAt: opened.AddMinutes(1),
            CurrentQuestion: 3,
            QuestionCount: 12);
        var (vm, _) = await LoadAsync(summary);

        Assert.That(vm.StatusText, Is.EqualTo("Вопрос 3/12"));
        Assert.That(vm.StatusTooltipText, Is.EqualTo("В процессе — вопрос 3 из 12"));
        Assert.That(vm.HasQuestionProgress, Is.True);

        var newer = summary with
        {
            CurrentQuestion = 7,
            ProgressUpdatedAt = opened.AddMinutes(2)
        };
        vm.NotifyListRevision(newer);
        await vm.RefreshCommand.ExecuteAsync(null);

        Assert.That(vm.StatusText, Is.EqualTo("Вопрос 7/12"));
        Assert.That(vm.CurrentQuestion, Is.EqualTo(7));
        Assert.That(vm.QuestionCount, Is.EqualTo(12));
    }

    private static QuizAttemptSummary OpenedSummary(
        DateTimeOffset? openedAt = null,
        DateTimeOffset? progressUpdatedAt = null)
    {
        var opened = openedAt ?? QuizContentFixtures.CreatedAt;
        return new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Opened,
            opened,
            SubmittedAt: null,
            Correct: 0,
            Total: 1,
            ProgressUpdatedAt: progressUpdatedAt ?? opened.AddMinutes(1));
    }

    private static Task<(QuizAttemptAnswersViewModel Vm, QuizAttemptSummary Summary)> LoadOpenedAsync(
        Func<Guid, CancellationToken, Task<QuizAttemptDetail>>? loadDetail = null,
        DateTimeOffset? openedAt = null,
        DateTimeOffset? progressUpdatedAt = null) =>
        LoadAsync(OpenedSummary(openedAt, progressUpdatedAt), loadDetail);

    private static Task<(QuizAttemptAnswersViewModel Vm, QuizAttemptSummary Summary)> LoadSubmittedAsync()
    {
        var opened = QuizContentFixtures.CreatedAt;
        var submittedAt = opened.AddMinutes(5);
        var summary = new QuizAttemptSummary(
            Guid.NewGuid(),
            "Alice",
            QuizAttemptStatus.Submitted,
            opened,
            submittedAt,
            Correct: 1,
            Total: 1,
            ProgressUpdatedAt: submittedAt);
        return LoadAsync(summary);
    }

    private static async Task<(QuizAttemptAnswersViewModel Vm, QuizAttemptSummary Summary)> LoadAsync(
        QuizAttemptSummary summary,
        Func<Guid, CancellationToken, Task<QuizAttemptDetail>>? loadDetail = null)
    {
        loadDetail ??= (id, _) => Task.FromResult(Detail(id, "Paris", isCorrect: summary.Correct == 1));
        var vm = new QuizAttemptAnswersViewModel(
            summary.Id,
            summary.FullName,
            summary.Status,
            summary.Correct,
            summary.Total,
            summary.ProgressUpdatedAt,
            loadDetail,
            currentQuestion: summary.CurrentQuestion,
            questionCount: summary.QuestionCount);
        await vm.LoadSnapshotAsync();
        Assert.That(vm.HasError, Is.False);
        return (vm, summary);
    }

    private static QuizAttemptDetail Detail(Guid attemptId, string answerText, bool isCorrect = true)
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
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, answerText)]);
        var grade = new QuizGrade(isCorrect ? 1 : 0, 1, [new QuestionGrade(questionId, isCorrect)]);
        return new QuizAttemptDetail(
            attemptId,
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

        Assert.Fail("Timed out waiting for answers snapshot to update.");
    }
}
