using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizAttemptAnswersImagePreviewTests
{
    private static readonly byte[] DummyBytes = [1, 2, 3, 4];
    private static readonly string?[] DeduplicationInputs = ["img-1", "img-1", null, "  ", "img-boom", "img-1"];
    private static readonly string[] ExpectedTwoIds = ["img-1", "img-2"];
    private static readonly string[] ExpectedDedupCalls = ["img-1", "img-boom"];
    private static readonly string[] ExpectedOnlyImg2 = ["img-2"];
    private static readonly string[] ExpectedOnlyImg1 = ["img-1"];

    [Test]
    public void TryParse_MapsQuestionImageIds_IgnoringWhitespaceAndDeletedQuestions()
    {
        var q1 = Guid.NewGuid();
        var q2 = Guid.NewGuid();
        var q3 = Guid.NewGuid();
        var deletedQuestion = Guid.NewGuid();

        var detail = CreateDetail(
            [q1, q2, q3],
            new Dictionary<Guid, string>
            {
                [q1] = "img-1",
                [q2] = "   ",
                [deletedQuestion] = "img-deleted"
            });

        var parsed = AttemptAnswersReview.TryParse(detail, out var items, out _, out _);

        Assert.That(parsed, Is.True);
        Assert.That(items, Has.Count.EqualTo(3));
        Assert.That(items[0].ImageId, Is.EqualTo("img-1"));
        Assert.That(items[1].ImageId, Is.Null);
        Assert.That(items[2].ImageId, Is.Null);
    }

    [Test]
    public async Task Store_LoadAllAsync_DeduplicatesRepeatedIdsAndSwallowsLoaderErrors()
    {
        var calls = new List<string>();
        var store = new AttemptImagePreviewStore(
            (id, _) =>
            {
                calls.Add(id);
                if (id == "img-boom")
                {
                    throw new InvalidOperationException("boom");
                }

                return Task.FromResult<QuizImageData?>(null);
            },
            _ => null);

        var loaded = await store.LoadAllAsync(
            DeduplicationInputs,
            CancellationToken.None);

        Assert.That(calls, Is.EquivalentTo(ExpectedDedupCalls));
        Assert.That(loaded, Is.Empty);
    }

    [Test]
    public void Store_LoadAllAsync_PropagatesCancellation()
    {
        using var cts = new CancellationTokenSource();
        var store = new AttemptImagePreviewStore(
            async (_, token) =>
            {
                await cts.CancelAsync();
                token.ThrowIfCancellationRequested();
                return null;
            },
            _ => null);

        Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await store.LoadAllAsync(["img-1"], cts.Token));
    }

    [Test]
    public async Task Store_LoadAllAsync_DoesNotCacheNullOrFailedLoads_RetriesNextTime()
    {
        var calls = new Dictionary<string, int>(StringComparer.Ordinal);
        var store = new AttemptImagePreviewStore(
            (id, _) =>
            {
                var attempt = calls.GetValueOrDefault(id) + 1;
                calls[id] = attempt;
                if (attempt == 1)
                {
                    return id == "img-boom"
                        ? Task.FromException<QuizImageData?>(new IOException("transient"))
                        : Task.FromResult<QuizImageData?>(null);
                }

                return Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 10, 10, DummyBytes));
            },
            _ => null);

        var first = await store.LoadAllAsync(["img-null", "img-boom"], CancellationToken.None);
        var second = await store.LoadAllAsync(["img-null", "img-boom"], CancellationToken.None);

        Assert.That(first, Is.Empty);
        Assert.That(second, Is.Empty);
        Assert.That(calls["img-null"], Is.EqualTo(2));
        Assert.That(calls["img-boom"], Is.EqualTo(2));
    }

    [Test]
    public async Task ViewModel_LoadSnapshotAsync_InvokesLoaderAndPreservesTextOnErrorsOrMissingLoader()
    {
        var q1 = Guid.NewGuid();
        var q2 = Guid.NewGuid();
        var detail = CreateDetail(
            [q1, q2],
            new Dictionary<Guid, string>
            {
                [q1] = "img-1",
                [q2] = "img-2"
            });

        var requestedIds = new List<string>();
        using var vmWithErrors = new QuizAttemptAnswersViewModel(
            CreateSummary(detail.Id),
            (_, _) => Task.FromResult(detail),
            loadImage: (id, _) =>
            {
                requestedIds.Add(id);
                return id == "img-1"
                    ? Task.FromException<QuizImageData?>(new IOException("disk error"))
                    : Task.FromResult<QuizImageData?>(null);
            });

        await vmWithErrors.LoadSnapshotAsync();

        Assert.That(vmWithErrors.HasError, Is.False);
        Assert.That(vmWithErrors.Items, Has.Count.EqualTo(2));
        Assert.That(vmWithErrors.Items[0].AnswerText, Is.EqualTo("Ответ 1"));
        Assert.That(vmWithErrors.Items[0].ImageId, Is.EqualTo("img-1"));
        Assert.That(vmWithErrors.Items[1].AnswerText, Is.EqualTo("Ответ 2"));
        Assert.That(requestedIds, Is.EquivalentTo(ExpectedTwoIds));

        using var vmWithoutLoader = new QuizAttemptAnswersViewModel(
            CreateSummary(detail.Id),
            (_, _) => Task.FromResult(detail));

        await vmWithoutLoader.LoadSnapshotAsync();

        Assert.That(vmWithoutLoader.HasError, Is.False);
        Assert.That(vmWithoutLoader.Items, Has.Count.EqualTo(2));
        Assert.That(vmWithoutLoader.Items[0].HasImagePreview, Is.False);
    }

    [Test]
    public async Task ViewModel_LoadSnapshotAsync_CancellationDuringImageLoadDoesNotSetError()
    {
        var q1 = Guid.NewGuid();
        var detail = CreateDetail([q1], new Dictionary<Guid, string> { [q1] = "img-1" });
        using var cts = new CancellationTokenSource();

        using var vm = new QuizAttemptAnswersViewModel(
            CreateSummary(detail.Id),
            (_, _) => Task.FromResult(detail),
            cancellationToken: cts.Token,
            loadImage: async (_, token) =>
            {
                await cts.CancelAsync();
                token.ThrowIfCancellationRequested();
                return new QuizImageData("img-1", "image/png", 1, 1, DummyBytes);
            });

        await vm.LoadSnapshotAsync();

        Assert.That(vm.HasError, Is.False);
        Assert.That(vm.Items, Is.Empty);
    }

    [Test]
    public async Task ViewModel_LoadSnapshotAsync_SupersededWithoutThrow_SkipsImageLoader()
    {
        var q1 = Guid.NewGuid();
        var detail1 = CreateDetail([q1], new Dictionary<Guid, string> { [q1] = "img-1" });
        var detail2 = CreateDetail([q1], new Dictionary<Guid, string> { [q1] = "img-2" });
        var detail1Gate = new TaskCompletionSource<QuizAttemptDetail>(TaskCreationOptions.RunContinuationsAsynchronously);
        var detailCalls = 0;
        var requestedImages = new List<string>();

        using var vm = new QuizAttemptAnswersViewModel(
            CreateSummary(detail1.Id),
            (_, _) => ++detailCalls == 1 ? detail1Gate.Task : Task.FromResult(detail2),
            loadImage: (id, _) =>
            {
                requestedImages.Add(id);
                return Task.FromResult<QuizImageData?>(null);
            });

        var load1 = vm.LoadSnapshotAsync();
        await vm.LoadSnapshotAsync();

        detail1Gate.SetResult(detail1);
        await load1;

        Assert.That(requestedImages, Is.EqualTo(ExpectedOnlyImg2));
        Assert.That(vm.Items, Has.Count.EqualTo(1));
        Assert.That(vm.Items[0].ImageId, Is.EqualTo("img-2"));
    }

    [Test]
    public void Store_LoadAllAsync_CancelledWithoutThrow_StopsBeforeDecodeAndNextImage()
    {
        var requestedIds = new List<string>();
        var decodeCalls = 0;
        using var cts = new CancellationTokenSource();
        var store = new AttemptImagePreviewStore(
            (id, _) =>
            {
                requestedIds.Add(id);
                cts.Cancel();
                return Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 1, 1, DummyBytes));
            },
            _ =>
            {
                decodeCalls++;
                return null;
            });

        Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await store.LoadAllAsync(ExpectedTwoIds, cts.Token));
        Assert.That(requestedIds, Is.EqualTo(ExpectedOnlyImg1));
        Assert.That(decodeCalls, Is.Zero);
    }

    [Test]
    public async Task Panel_OpenAnswersCommand_WiresImageServiceToAnswersViewModel()
    {
        await using var host = new AttemptsPanelTestHost();
        AttemptsPanelTestHost.SilenceAnswersWindow(host.Panel);

        var quiz = QuizContentFixtures.SingleChoiceQuiz();
        host.Attach(quiz);

        var q1 = quiz.Questions[0].Id;
        var summary = AttemptsPanelTestHost.Summary("Alice", QuizAttemptStatus.Submitted, 1, 1, QuizContentFixtures.CreatedAt.AddMinutes(1));
        var detail = CreateDetail([q1], new Dictionary<Guid, string> { [q1] = "img-panel" }, summary.Id);
        host.Attempts.SeedDetail(summary.Id, detail);
        host.Images.Seed(new QuizImageData("img-panel", "image/png", 10, 10, DummyBytes));

        await host.Panel.OpenAnswersCommand.ExecuteAsync(new QuizAttemptRowViewModel(summary));

        Assert.That(host.Panel.OpenAnswersViewModel, Is.Not.Null);
        Assert.That(host.Panel.OpenAnswersViewModel!.Items, Has.Count.EqualTo(1));
        Assert.That(host.Panel.OpenAnswersViewModel.Items[0].ImageId, Is.EqualTo("img-panel"));
        Assert.That(host.Images.RequestedIds, Does.Contain("img-panel"));
        Assert.That(host.Panel.OpenAnswersViewModel.HasError, Is.False);
    }

    [Test]
    public async Task Controller_DisposesPreviousViewModel_OnStudentSwitch_CloseOpen_AndWindowClosed()
    {
        var q1 = Guid.NewGuid();
        using var cts = new CancellationTokenSource();
        var controller = new AttemptAnswersWindowController(
            () => false,
            () => cts.Token,
            (attemptId, _) => Task.FromResult(CreateDetail([q1], null, attemptId)))
        {
            ShowAnswers = _ => { },
            ActivateAnswers = () => { },
            CloseAnswers = () => { }
        };

        var alice = new QuizAttemptRowViewModel(AttemptsPanelTestHost.Summary("Alice", QuizAttemptStatus.Submitted, 1, 1));
        var bob = new QuizAttemptRowViewModel(AttemptsPanelTestHost.Summary("Bob", QuizAttemptStatus.Submitted, 1, 1));
        var carol = new QuizAttemptRowViewModel(AttemptsPanelTestHost.Summary("Carol", QuizAttemptStatus.Submitted, 1, 1));

        await controller.OpenAsync(alice);
        var aliceVm = controller.OpenAnswersViewModel!;
        Assert.That(aliceVm.IsDisposed, Is.False);

        await controller.OpenAsync(bob);
        var bobVm = controller.OpenAnswersViewModel!;
        Assert.That(aliceVm.IsDisposed, Is.True);
        Assert.That(bobVm.IsDisposed, Is.False);

        controller.CloseOpen();
        Assert.That(bobVm.IsDisposed, Is.True);

        await controller.OpenAsync(carol);
        var carolVm = controller.OpenAnswersViewModel!;
        Assert.That(carolVm.IsDisposed, Is.False);

        controller.NotifyWindowClosed();
        Assert.That(carolVm.IsDisposed, Is.True);
    }

    private static QuizAttemptSummary CreateSummary(Guid id) =>
        new(
            id,
            "Иван Иванов",
            QuizAttemptStatus.Submitted,
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt.AddMinutes(2),
            1,
            1);

    private static QuizAttemptDetail CreateDetail(
        IReadOnlyList<Guid> questionIds,
        IReadOnlyDictionary<Guid, string>? questionImageIds,
        Guid? attemptId = null)
    {
        var questions = questionIds
            .Select((id, index) => new QuizSnapshotQuestion(
                id,
                $"Вопрос {index + 1}",
                QuestionType.OpenText,
                $"Ответ {index + 1}",
                []))
            .ToArray();
        var snapshot = new QuizSnapshot(Guid.NewGuid(), "Тест", "AAAA2B", questions);
        var submission = new QuizSubmission(
            questionIds.Select((id, index) => new SubmittedAnswer(id, null, $"Ответ {index + 1}")).ToArray());
        var grade = new QuizGrade(
            questionIds.Count,
            questionIds.Count,
            questionIds.Select(id => new QuestionGrade(id, true)).ToArray());

        return new QuizAttemptDetail(
            attemptId ?? Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
            questionImageIds);
    }
}
