using System.Text.Json;
using Avalonia.Headless.NUnit;
using Avalonia.Media.Imaging;
using SkiaSharp;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class AttemptImagePreviewCacheConcurrencyTests
{
    [AvaloniaTest]
    public async Task CommitItems_ConcurrentCalls_SerializesCommitsAndRejectsStaleGeneration()
    {
        var png1 = AttemptAnswersWindowHelpers.CreatePngBytes(40, 30, new SKColor(10, 100, 200));
        var png2 = AttemptAnswersWindowHelpers.CreatePngBytes(50, 30, new SKColor(200, 100, 10));
        using var cache = new AttemptImagePreviewCache(
            (id, _) => Task.FromResult<QuizImageData?>(
                new QuizImageData(id, "image/png", 40, 30, id == "img-1" ? png1 : png2)));

        var prepared1 = await cache.PrepareAsync(["img-1"], CancellationToken.None);
        var prepared2 = await cache.PrepareAsync(["img-2"], CancellationToken.None);
        var b1 = prepared1.TryGet("img-1");
        var b2 = prepared2.TryGet("img-2");
        Assert.That(b1, Is.Not.Null);
        Assert.That(b2, Is.Not.Null);

        IReadOnlyList<AttemptAnswerItemViewModel> currentItems = [];
        IReadOnlyList<AttemptAnswerItemViewModel>? wrapped1 = null;
        var commit2Built = false;
        var commit2Assigned = false;

        using var commit1Entered = new ManualResetEventSlim(false);
        using var releaseCommit1 = new ManualResetEventSlim(false);

        var commit1Task = Task.Run(() => cache.CommitItems(
            prepared1,
            () => wrapped1 = [CreateItem("img-1", prepared1)],
            () => currentItems,
            items =>
            {
                commit1Entered.Set();
                releaseCommit1.Wait();
                currentItems = items;
            },
            () => false));

        Task<bool>? commit2Task = null;
        bool committed1;
        bool committed2;
        try
        {
            commit1Entered.Wait();

            commit2Task = Task.Run(() => cache.CommitItems(
                prepared2,
                () =>
                {
                    commit2Built = true;
                    return [CreateItem("img-2", prepared2)];
                },
                () => currentItems,
                items =>
                {
                    commit2Assigned = true;
                    currentItems = items;
                },
                () => false));

            // Commit 2 must wait on the commit gate rather than disposing B1 or overwriting Items.
            Assert.That(commit2Task.Wait(30), Is.False);
            Assert.That(b1!.PixelSize.Width, Is.EqualTo(40));
        }
        finally
        {
            releaseCommit1.Set();
            committed1 = await commit1Task;
            committed2 = commit2Task is not null && await commit2Task;
        }

        Assert.That(committed1, Is.True);
        Assert.That(committed2, Is.False);
        Assert.That(commit2Built, Is.False);
        Assert.That(commit2Assigned, Is.False);
        Assert.That(currentItems, Is.SameAs(wrapped1));
        Assert.That(currentItems[0].ImagePreview, Is.SameAs(b1));
        Assert.That(b1.PixelSize.Width, Is.EqualTo(40));
        Assert.That(() => _ = b2!.PixelSize, Throws.InstanceOf<ObjectDisposedException>());
    }

    [AvaloniaTest]
    public async Task CommitItems_DisposeDuringAssign_ClearsPreviewsDisposesBitmapsAndReturnsFalse()
    {
        var png1 = AttemptAnswersWindowHelpers.CreatePngBytes(40, 30, new SKColor(20, 120, 200));
        using var cache = new AttemptImagePreviewCache(
            (id, _) => Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 40, 30, png1)));

        var prepared = await cache.PrepareAsync(["img-1"], CancellationToken.None);
        var b1 = prepared.TryGet("img-1");
        Assert.That(b1, Is.Not.Null);

        IReadOnlyList<AttemptAnswerItemViewModel> currentItems = [];
        IReadOnlyList<AttemptAnswerItemViewModel>? wrapped = null;
        using var assignEntered = new ManualResetEventSlim(false);
        using var releaseAssign = new ManualResetEventSlim(false);

        var commitTask = Task.Run(() => cache.CommitItems(
            prepared,
            () => wrapped = [CreateItem("img-1", prepared)],
            () => currentItems,
            items =>
            {
                currentItems = items;
                assignEntered.Set();
                releaseAssign.Wait();
            },
            () => false));

        bool committed;
        try
        {
            assignEntered.Wait();
            cache.Dispose();
        }
        finally
        {
            releaseAssign.Set();
            committed = await commitTask;
        }

        Assert.That(committed, Is.False);
        Assert.That(wrapped, Is.Not.Null);
        Assert.That(wrapped![0].ImagePreview, Is.Null);
        Assert.That(() => _ = b1!.PixelSize, Throws.InstanceOf<ObjectDisposedException>());
    }

    [AvaloniaTest]
    public async Task ViewModel_DisposeDuringItemsAssignment_DoesNotApplyRevisionOrLeakBitmaps()
    {
        var q1 = Guid.NewGuid();
        var png = AttemptAnswersWindowHelpers.CreatePngBytes(60, 40, new SKColor(30, 150, 90));
        var detail = CreateDetail(q1, "img-1");
        var summary = new QuizAttemptSummary(
            detail.Id,
            "Смирнова Анна",
            QuizAttemptStatus.Opened,
            new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero),
            null,
            null,
            null);

        using var vm = new QuizAttemptAnswersViewModel(
            summary,
            (_, _) => Task.FromResult(detail),
            loadImage: (id, _) => Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 60, 40, png)));

        Bitmap? observedBitmap = null;
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(QuizAttemptAnswersViewModel.Items) && vm.Items.Count > 0)
            {
                observedBitmap = vm.Items[0].ImagePreview;
                vm.Dispose();
            }
        };

        await vm.LoadSnapshotAsync();

        Assert.That(vm.IsDisposed, Is.True);
        Assert.That(observedBitmap, Is.Not.Null);
        Assert.That(vm.Items[0].ImagePreview, Is.Null);
        Assert.That(vm.ScoreText, Is.EqualTo("—"));
        Assert.That(() => _ = observedBitmap!.PixelSize, Throws.InstanceOf<ObjectDisposedException>());
    }

    [AvaloniaTest]
    public async Task CommitItems_BuildItemsThrows_DisposesPreparedBitmaps()
    {
        var png1 = AttemptAnswersWindowHelpers.CreatePngBytes(40, 30, new SKColor(50, 90, 170));
        using var cache = new AttemptImagePreviewCache(
            (id, _) => Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 40, 30, png1)));

        var prepared = await cache.PrepareAsync(["img-1"], CancellationToken.None);
        var b1 = prepared.TryGet("img-1");
        Assert.That(b1, Is.Not.Null);

        IReadOnlyList<AttemptAnswerItemViewModel> currentItems = [];

        Assert.Throws<InvalidOperationException>(() => cache.CommitItems(
            prepared,
            () => throw new InvalidOperationException("build failed"),
            () => currentItems,
            items => currentItems = items,
            () => false));

        Assert.That(() => _ = b1!.PixelSize, Throws.InstanceOf<ObjectDisposedException>());
    }

    [AvaloniaTest]
    public async Task CommitItems_AssignItemsThrows_ClearsPreviewsDisposesAllBitmapsAndRecovers()
    {
        var png0 = AttemptAnswersWindowHelpers.CreatePngBytes(40, 30, new SKColor(10, 20, 30));
        var png1 = AttemptAnswersWindowHelpers.CreatePngBytes(40, 30, new SKColor(200, 40, 50));
        var png2 = AttemptAnswersWindowHelpers.CreatePngBytes(40, 30, new SKColor(40, 200, 60));
        var bytesById = new Dictionary<string, byte[]>
        {
            ["img-0"] = png0,
            ["img-1"] = png1,
            ["img-2"] = png2,
        };
        using var cache = new AttemptImagePreviewCache(
            (id, _) => Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 40, 30, bytesById[id])));

        var prepared0 = await cache.PrepareAsync(["img-0"], CancellationToken.None);
        var b0 = prepared0.TryGet("img-0");
        IReadOnlyList<AttemptAnswerItemViewModel> currentItems = [];
        Assert.That(cache.CommitItems(
            prepared0,
            () => [CreateItem("img-0", prepared0)],
            () => currentItems,
            items => currentItems = items,
            () => false), Is.True);

        var oldItems = currentItems;
        var prepared1 = await cache.PrepareAsync(["img-1"], CancellationToken.None);
        var b1 = prepared1.TryGet("img-1");
        IReadOnlyList<AttemptAnswerItemViewModel>? wrapped1 = null;

        Assert.Throws<InvalidOperationException>(() => cache.CommitItems(
            prepared1,
            () => wrapped1 = [CreateItem("img-1", prepared1)],
            () => currentItems,
            _ => throw new InvalidOperationException("assign failed"),
            () => false));

        Assert.That(oldItems[0].ImagePreview, Is.Null);
        Assert.That(wrapped1![0].ImagePreview, Is.Null);
        Assert.That(() => _ = b0!.PixelSize, Throws.InstanceOf<ObjectDisposedException>());
        Assert.That(() => _ = b1!.PixelSize, Throws.InstanceOf<ObjectDisposedException>());

        var prepared2 = await cache.PrepareAsync(["img-2"], CancellationToken.None);
        var b2 = prepared2.TryGet("img-2");
        Assert.That(cache.CommitItems(
            prepared2,
            () => [CreateItem("img-2", prepared2)],
            () => currentItems,
            items => currentItems = items,
            () => false), Is.True);
        Assert.That(currentItems[0].ImagePreview, Is.SameAs(b2));
        Assert.That(b2!.PixelSize.Width, Is.EqualTo(40));
    }

    [AvaloniaTest]
    public async Task CommitItems_StaleBeforeBuildItems_SkipsBuildItemsAndDisposesBitmaps()
    {
        var png1 = AttemptAnswersWindowHelpers.CreatePngBytes(40, 30, new SKColor(80, 90, 100));
        using var cache = new AttemptImagePreviewCache(
            (id, _) => Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 40, 30, png1)));

        var prepared = await cache.PrepareAsync(["img-1"], CancellationToken.None);
        var b1 = prepared.TryGet("img-1");
        var built = false;

        var committed = cache.CommitItems(
            prepared,
            () =>
            {
                built = true;
                return [CreateItem("img-1", prepared)];
            },
            () => [],
            _ => { },
            () => true);

        Assert.That(committed, Is.False);
        Assert.That(built, Is.False);
        Assert.That(() => _ = b1!.PixelSize, Throws.InstanceOf<ObjectDisposedException>());
    }

    private static AttemptAnswerItemViewModel CreateItem(string imageId, PreparedAttemptImages prepared) =>
        new(
            new AttemptAnswerReviewItem(
                1,
                "Вопрос 1",
                "верно",
                "Ответ 1",
                ImageId: imageId),
            attemptSubmitted: true,
            commands: null,
            imagePreview: prepared.TryGet(imageId));

    private static QuizAttemptDetail CreateDetail(Guid questionId, string imageId)
    {
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Тест",
            "AAAA2B",
            [new QuizSnapshotQuestion(questionId, "Вопрос 1", QuestionType.OpenText, "Ответ 1", [])]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "Ответ 1")]);
        var grade = new QuizGrade(1, 1, [new QuestionGrade(questionId, true)]);

        return new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
            new Dictionary<Guid, string> { [questionId] = imageId });
    }
}
