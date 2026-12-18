using System.Collections.Concurrent;
using System.Text.Json;
using Avalonia.Headless.NUnit;
using SkiaSharp;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class AttemptImagePreviewStoreTests
{
    [AvaloniaTest]
    public async Task LoadAllAsync_EvictsLeastRecentlyUsed_WithoutDisposingEvictedBitmap()
    {
        var calls = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        var png = AttemptAnswersWindowHelpers.CreatePngBytes(64, 48, new SKColor(40, 120, 200));
        var store = new AttemptImagePreviewStore(
            (id, _) =>
            {
                calls.AddOrUpdate(id, 1, (_, count) => count + 1);
                return Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 64, 48, png));
            },
            maxEntries: 2);

        var r1 = await store.LoadAllAsync(["img-1"], CancellationToken.None);
        var r2 = await store.LoadAllAsync(["img-2"], CancellationToken.None);
        var b1 = r1["img-1"];
        var b2 = r2["img-2"];

        // Touch img-1 so img-2 becomes LRU, then insert img-3 to evict img-2.
        var r1Touch = await store.LoadAllAsync(["img-1"], CancellationToken.None);
        var r3 = await store.LoadAllAsync(["img-3"], CancellationToken.None);
        var b3 = r3["img-3"];
        Assert.That(r1Touch["img-1"], Is.SameAs(b1));

        var r1And3 = await store.LoadAllAsync(["img-1", "img-3"], CancellationToken.None);
        Assert.That(r1And3["img-1"], Is.SameAs(b1));
        Assert.That(r1And3["img-3"], Is.SameAs(b3));
        Assert.That(calls["img-1"], Is.EqualTo(1));
        Assert.That(calls["img-3"], Is.EqualTo(1));

        // Evicted bitmap remains readable, and subsequent LoadAllAsync re-fetches img-2.
        Assert.That(b2.PixelSize.Width, Is.EqualTo(64));
        var r2Reloaded = await store.LoadAllAsync(["img-2"], CancellationToken.None);
        Assert.That(calls["img-2"], Is.EqualTo(2));
        Assert.That(r2Reloaded["img-2"], Is.Not.SameAs(b2));
        Assert.That(b2.PixelSize.Width, Is.EqualTo(64));
    }

    [AvaloniaTest]
    public async Task LoadAllAsync_Clear_DropsCacheWithoutDisposingActiveBitmap()
    {
        var fetchCount = 0;
        var png = AttemptAnswersWindowHelpers.CreatePngBytes(80, 50, new SKColor(180, 60, 90));
        var store = new AttemptImagePreviewStore((id, _) =>
        {
            fetchCount++;
            return Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 80, 50, png));
        });

        var first = await store.LoadAllAsync(["img-1"], CancellationToken.None);
        var firstBitmap = first["img-1"];
        Assert.That(fetchCount, Is.EqualTo(1));

        store.Clear();

        Assert.That(firstBitmap.PixelSize.Width, Is.EqualTo(80));
        var second = await store.LoadAllAsync(["img-1"], CancellationToken.None);
        Assert.That(fetchCount, Is.EqualTo(2));
        Assert.That(second["img-1"], Is.Not.SameAs(firstBitmap));
        Assert.That(firstBitmap.PixelSize.Width, Is.EqualTo(80));
    }

    [AvaloniaTest]
    public async Task LoadAllAsync_DownscalesOversizedImages_WhilePreservingSmallImages()
    {
        var images = new Dictionary<string, QuizImageData>(StringComparer.Ordinal)
        {
            ["small"] = new("small", "image/png", 96, 64, AttemptAnswersWindowHelpers.CreatePngBytes(96, 64, new SKColor(60, 160, 90))),
            ["tall"] = new("tall", "image/png", 1200, 900, AttemptAnswersWindowHelpers.CreatePngBytes(1200, 900, new SKColor(200, 120, 40))),
            ["wide"] = new("wide", "image/png", 3200, 300, AttemptAnswersWindowHelpers.CreatePngBytes(3200, 300, new SKColor(120, 90, 200))),
        };
        var store = new AttemptImagePreviewStore((id, _) => Task.FromResult<QuizImageData?>(images[id]));

        var loaded = await store.LoadAllAsync(["small", "tall", "wide"], CancellationToken.None);

        Assert.That(loaded["small"].PixelSize.Width, Is.EqualTo(96));
        Assert.That(loaded["small"].PixelSize.Height, Is.EqualTo(64));

        Assert.That(loaded["tall"].PixelSize.Height, Is.EqualTo(AttemptImagePreviewStore.MaxDecodeHeight));
        Assert.That(loaded["tall"].PixelSize.Width, Is.InRange(585, 588));

        Assert.That(loaded["wide"].PixelSize.Width, Is.EqualTo(AttemptImagePreviewStore.MaxDecodeWidth));
        Assert.That(loaded["wide"].PixelSize.Height, Is.EqualTo(150));
    }

    [AvaloniaTest]
    public async Task LoadAllAsync_ConcurrentMissesForSameImage_ReturnsCanonicalBitmapAndNeverDisposes()
    {
        var png = AttemptAnswersWindowHelpers.CreatePngBytes(80, 60, new SKColor(30, 140, 190));
        using var bothStarted = new CountdownEvent(2);
        var releaseLoader = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new AttemptImagePreviewStore(async (id, _) =>
        {
            bothStarted.Signal();
            await releaseLoader.Task;
            return new QuizImageData(id, "image/png", 80, 60, png);
        });

        var task1 = store.LoadAllAsync(["img-1"], CancellationToken.None);
        var task2 = store.LoadAllAsync(["img-1"], CancellationToken.None);
        Assert.That(bothStarted.Wait(TimeSpan.FromSeconds(5)), Is.True);
        releaseLoader.SetResult();

        var results = await Task.WhenAll(task1, task2);
        var b1 = results[0]["img-1"];
        var b2 = results[1]["img-1"];

        Assert.That(b2, Is.SameAs(b1));
        Assert.That(b1.PixelSize.Width, Is.EqualTo(80));
        Assert.That(b1.PixelSize.Height, Is.EqualTo(60));
    }

    [AvaloniaTest]
    public async Task LoadAllAsync_DoesNotCacheNullErrorOrCorruptDecode_RecoversWithRealBitmap()
    {
        var png = AttemptAnswersWindowHelpers.CreatePngBytes(40, 30, new SKColor(70, 150, 90));
        var calls = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        var store = new AttemptImagePreviewStore((id, _) =>
        {
            var attempt = calls.AddOrUpdate(id, 1, (_, count) => count + 1);
            if (attempt == 1)
            {
                return id switch
                {
                    "img-null" => Task.FromResult<QuizImageData?>(null),
                    "img-boom" => Task.FromException<QuizImageData?>(new IOException("transient")),
                    _ => Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 40, 30, [1, 2, 3, 4])),
                };
            }

            return Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 40, 30, png));
        });

        var first = await store.LoadAllAsync(["img-null", "img-boom", "img-corrupt"], CancellationToken.None);
        var second = await store.LoadAllAsync(["img-null", "img-boom", "img-corrupt"], CancellationToken.None);

        Assert.That(first, Is.Empty);
        Assert.That(second, Has.Count.EqualTo(3));
        Assert.That(second["img-null"].PixelSize.Width, Is.EqualTo(40));
        Assert.That(second["img-boom"].PixelSize.Width, Is.EqualTo(40));
        Assert.That(second["img-corrupt"].PixelSize.Width, Is.EqualTo(40));
        Assert.That(calls["img-null"], Is.EqualTo(2));
        Assert.That(calls["img-boom"], Is.EqualTo(2));
        Assert.That(calls["img-corrupt"], Is.EqualTo(2));
    }

    [AvaloniaTest]
    public async Task LoadAllAsync_ClearDuringInFlightLoad_DoesNotRepopulateClearedStore()
    {
        var png = AttemptAnswersWindowHelpers.CreatePngBytes(50, 40, new SKColor(120, 80, 190));
        var fetchCount = 0;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new AttemptImagePreviewStore(async (id, _) =>
        {
            var call = Interlocked.Increment(ref fetchCount);
            if (call == 1)
            {
                started.SetResult();
                await releaseFirst.Task;
            }

            return new QuizImageData(id, "image/png", 50, 40, png);
        });

        var inFlight = store.LoadAllAsync(["img-1"], CancellationToken.None);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        store.Clear();
        releaseFirst.SetResult();

        var firstResult = await inFlight;
        var secondResult = await store.LoadAllAsync(["img-1"], CancellationToken.None);

        Assert.That(firstResult["img-1"].PixelSize.Width, Is.EqualTo(50));
        Assert.That(fetchCount, Is.EqualTo(2));
        Assert.That(secondResult["img-1"], Is.Not.SameAs(firstResult["img-1"]));
    }

    [AvaloniaTest]
    public async Task Controller_SwitchingStudents_ReusesCachedBitmapsAcrossViewModels()
    {
        var q1 = Guid.NewGuid();
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        var aliceDetail = CreateDetail(aliceId, q1, "shared-img");
        var bobDetail = CreateDetail(bobId, q1, "shared-img");
        var png = AttemptAnswersWindowHelpers.CreatePngBytes(90, 60, new SKColor(50, 130, 210));
        var fetchCount = 0;

        using var cts = new CancellationTokenSource();
        var controller = new AttemptAnswersWindowController(
            () => false,
            () => cts.Token,
            (attemptId, _) => Task.FromResult(attemptId == aliceId ? aliceDetail : bobDetail))
        {
            LoadImage = (id, _) =>
            {
                fetchCount++;
                return Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 90, 60, png));
            },
            ShowAnswers = _ => { },
            ActivateAnswers = () => { },
            CloseAnswers = () => { }
        };

        var aliceRow = new QuizAttemptRowViewModel(CreateSummary(aliceId, "Alice"));
        var bobRow = new QuizAttemptRowViewModel(CreateSummary(bobId, "Bob"));

        await controller.OpenAsync(aliceRow);
        var aliceBitmap = controller.OpenAnswersViewModel!.Items[0].ImagePreview;
        Assert.That(aliceBitmap, Is.Not.Null);
        Assert.That(fetchCount, Is.EqualTo(1));

        await controller.OpenAsync(bobRow);
        var bobVm = controller.OpenAnswersViewModel;
        Assert.That(fetchCount, Is.EqualTo(1));
        Assert.That(bobVm.Items[0].ImagePreview, Is.SameAs(aliceBitmap));
        Assert.That(aliceBitmap!.PixelSize.Width, Is.EqualTo(90));
    }

    private static QuizAttemptSummary CreateSummary(Guid id, string fullName) =>
        new(
            id,
            fullName,
            QuizAttemptStatus.Submitted,
            new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 11, 1, 9, 5, 0, TimeSpan.Zero),
            1,
            1);

    private static QuizAttemptDetail CreateDetail(Guid attemptId, Guid questionId, string imageId)
    {
        var snapshot = new QuizSnapshot(
            Guid.NewGuid(),
            "Тест",
            "AAAA2B",
            [new QuizSnapshotQuestion(questionId, "Вопрос 1", QuestionType.OpenText, "Ответ 1", [])]);
        var submission = new QuizSubmission([new SubmittedAnswer(questionId, null, "Ответ 1")]);
        var grade = new QuizGrade(1, 1, [new QuestionGrade(questionId, true)]);

        return new QuizAttemptDetail(
            attemptId,
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
            new Dictionary<Guid, string> { [questionId] = imageId });
    }
}
