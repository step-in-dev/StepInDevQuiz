using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.NUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class QuizAttemptAnswersImagePreviewTests
{
    [AvaloniaTest]
    public void QuestionWithImage_ShowsBitmapPreview_AndQuestionWithoutImage_HidesImageControl()
    {
        var q1 = Guid.NewGuid();
        var q2 = Guid.NewGuid();
        var png = AttemptAnswersWindowHelpers.CreatePngBytes(120, 80, new SKColor(52, 120, 210));
        var detail = CreateDetail(
            [q1, q2],
            new Dictionary<Guid, string> { [q1] = "img-1" });

        using var vm = CreateViewModel(
            detail,
            images: new Dictionary<string, byte[]> { ["img-1"] = png });
        vm.LoadSnapshotAsync().GetAwaiter().GetResult();

        var window = ShowWindow(vm);
        try
        {
            var images = window.GetVisualDescendants()
                .OfType<Image>()
                .Where(img => img.Classes.Contains("attempt-question-image"))
                .ToList();

            Assert.That(images, Has.Count.EqualTo(2));
            Assert.That(images[0].IsVisible, Is.True);
            Assert.That(images[0].Source, Is.InstanceOf<Bitmap>());
            Assert.That(images[1].IsVisible, Is.False);
            Assert.That(images[1].Source, Is.Null);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void ImageSizing_RespectsDownOnly_MaxHeight220_AndScrollBarBounds()
    {
        var qSmall = Guid.NewGuid();
        var qTall = Guid.NewGuid();
        var qWide = Guid.NewGuid();
        var detail = CreateDetail(
            [qSmall, qTall, qWide],
            new Dictionary<Guid, string>
            {
                [qSmall] = "small",
                [qTall] = "tall",
                [qWide] = "wide"
            });

        using var vm = CreateViewModel(
            detail,
            images: new Dictionary<string, byte[]>
            {
                ["small"] = AttemptAnswersWindowHelpers.CreatePngBytes(96, 64, new SKColor(60, 160, 90)),
                ["tall"] = AttemptAnswersWindowHelpers.CreatePngBytes(320, 400, new SKColor(200, 120, 40)),
                ["wide"] = AttemptAnswersWindowHelpers.CreatePngBytes(1200, 200, new SKColor(120, 90, 200))
            });
        vm.LoadSnapshotAsync().GetAwaiter().GetResult();

        var window = ShowWindow(vm, width: 560, height: 420);
        try
        {
            var images = window.GetVisualDescendants()
                .OfType<Image>()
                .Where(img => img.Classes.Contains("attempt-question-image"))
                .ToList();

            Assert.That(images, Has.Count.EqualTo(3));

            // Small image (96x64): not upscaled
            Assert.That(images[0].Bounds.Width, Is.LessThanOrEqualTo(96.5));
            Assert.That(images[0].Bounds.Height, Is.LessThanOrEqualTo(64.5));

            // Tall image (320x400): clamped to MaxHeight="220"
            Assert.That(images[1].Bounds.Height, Is.LessThanOrEqualTo(220.5));
            Assert.That(images[1].Bounds.Height, Is.GreaterThan(200));

            // Wide image (1200x200): fits inside prompt column without overlapping vertical scrollbar
            var scrollBar = window.GetVisualDescendants()
                .OfType<ScrollBar>()
                .FirstOrDefault(sb => sb.Orientation == Avalonia.Layout.Orientation.Vertical && sb.IsVisible);
            Assert.That(scrollBar, Is.Not.Null);

            var wideTopRight = images[2].TranslatePoint(new Point(images[2].Bounds.Width, 0), window);
            var scrollBarTopLeft = scrollBar!.TranslatePoint(new Point(0, 0), window);
            Assert.That(wideTopRight, Is.Not.Null);
            Assert.That(scrollBarTopLeft, Is.Not.Null);
            Assert.That(wideTopRight!.Value.X, Is.LessThanOrEqualTo(scrollBarTopLeft!.Value.X + 0.5));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void Refresh_ReusesUnchangedBitmap_ReplacesChangedBitmap_AndClearsRemovedImage()
    {
        var q1 = Guid.NewGuid();
        string? currentImageId = "img-a";
        var images = new Dictionary<string, byte[]>
        {
            ["img-a"] = AttemptAnswersWindowHelpers.CreatePngBytes(80, 60, new SKColor(20, 120, 200)),
            ["img-b"] = AttemptAnswersWindowHelpers.CreatePngBytes(100, 70, new SKColor(200, 60, 80))
        };

        QuizAttemptDetail BuildCurrentDetail() =>
            CreateDetail(
                [q1],
                currentImageId is null
                    ? null
                    : new Dictionary<Guid, string> { [q1] = currentImageId });

        var fetchCount = 0;
        using var vm = new QuizAttemptAnswersViewModel(
            CreateSummary(Guid.NewGuid()),
            (_, _) => Task.FromResult(BuildCurrentDetail()),
            loadImage: (id, _) =>
            {
                fetchCount++;
                return Task.FromResult<QuizImageData?>(
                    images.TryGetValue(id, out var bytes)
                        ? new QuizImageData(id, "image/png", 100, 100, bytes)
                        : null);
            });

        vm.LoadSnapshotAsync().GetAwaiter().GetResult();
        var window = ShowWindow(vm);
        try
        {
            var firstBitmap = vm.Items[0].ImagePreview;
            Assert.That(firstBitmap, Is.Not.Null);
            Assert.That(fetchCount, Is.EqualTo(1));

            // Refresh with same ImageId -> reuses exact same Bitmap instance without re-fetching
            vm.LoadSnapshotAsync().GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();
            Assert.That(vm.Items[0].ImagePreview, Is.SameAs(firstBitmap));
            Assert.That(fetchCount, Is.EqualTo(1));

            // Refresh with different ImageId -> switches to new Bitmap while keeping prior bitmap valid
            currentImageId = "img-b";
            vm.LoadSnapshotAsync().GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();
            var secondBitmap = vm.Items[0].ImagePreview;
            Assert.That(secondBitmap, Is.Not.Null);
            Assert.That(secondBitmap, Is.Not.SameAs(firstBitmap));
            Assert.That(fetchCount, Is.EqualTo(2));
            Assert.That(firstBitmap!.PixelSize.Width, Is.GreaterThan(0));

            // Switching back to "img-a" reuses cached firstBitmap without re-fetching
            currentImageId = "img-a";
            vm.LoadSnapshotAsync().GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();
            Assert.That(vm.Items[0].ImagePreview, Is.SameAs(firstBitmap));
            Assert.That(fetchCount, Is.EqualTo(2));

            // Refresh after image removal -> hides Image control while bitmaps stay valid
            currentImageId = null;
            vm.LoadSnapshotAsync().GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();
            Assert.That(vm.Items[0].HasImagePreview, Is.False);
            Assert.That(vm.Items[0].ImagePreview, Is.Null);
            Assert.That(firstBitmap.PixelSize.Width, Is.GreaterThan(0));
            Assert.That(secondBitmap!.PixelSize.Width, Is.GreaterThan(0));

            var imageControl = window.GetVisualDescendants()
                .OfType<Image>()
                .Single(img => img.Classes.Contains("attempt-question-image"));
            Assert.That(imageControl.IsVisible, Is.False);
            Assert.That(imageControl.Source, Is.Null);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void Dispose_PreservesItemsAndValidBitmap_AndRendersWithoutThrowing()
    {
        var q1 = Guid.NewGuid();
        var detail = CreateDetail([q1], new Dictionary<Guid, string> { [q1] = "img-1" });
        using var vm = CreateViewModel(
            detail,
            images: new Dictionary<string, byte[]>
            {
                ["img-1"] = AttemptAnswersWindowHelpers.CreatePngBytes(120, 80, new SKColor(80, 140, 200))
            });
        vm.LoadSnapshotAsync().GetAwaiter().GetResult();

        var window = ShowWindow(vm);
        try
        {
            var bitmap = vm.Items[0].ImagePreview;
            Assert.That(bitmap, Is.Not.Null);
            Assert.That(vm.Items[0].HasImagePreview, Is.True);

            vm.Dispose();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            Assert.That(vm.Items, Has.Count.EqualTo(1));
            Assert.That(vm.Items[0].AnswerText, Is.EqualTo("Ответ 1"));
            Assert.That(vm.Items[0].ImagePreview, Is.SameAs(bitmap));
            Assert.That(vm.Items[0].HasImagePreview, Is.True);
            Assert.That(bitmap!.PixelSize.Width, Is.GreaterThan(0));

            var imageControl = window.GetVisualDescendants()
                .OfType<Image>()
                .Single(img => img.Classes.Contains("attempt-question-image"));
            Assert.That(imageControl.IsVisible, Is.True);
            Assert.That(imageControl.Source, Is.SameAs(bitmap));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public async Task OverlappingLoads_DiscardStaleSnapshot_AndKeepLatestBitmap()
    {
        var q1 = Guid.NewGuid();
        var q2 = Guid.NewGuid();
        var detail1 = CreateDetail([q1], new Dictionary<Guid, string> { [q1] = "img-1" });
        var detailA = CreateDetail([q1, q2], new Dictionary<Guid, string> { [q1] = "img-1", [q2] = "img-2" });
        var detailB = CreateDetail([q1], new Dictionary<Guid, string> { [q1] = "img-3" });

        var detailQueue = new Queue<QuizAttemptDetail>([detail1, detailA, detailB]);
        var img2Gate = new TaskCompletionSource<QuizImageData?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var imgBytes = new Dictionary<string, byte[]>
        {
            ["img-1"] = AttemptAnswersWindowHelpers.CreatePngBytes(60, 40, new SKColor(10, 100, 200)),
            ["img-2"] = AttemptAnswersWindowHelpers.CreatePngBytes(60, 40, new SKColor(200, 100, 10)),
            ["img-3"] = AttemptAnswersWindowHelpers.CreatePngBytes(60, 40, new SKColor(20, 180, 90)),
        };

        using var vm = new QuizAttemptAnswersViewModel(
            CreateSummary(Guid.NewGuid()),
            (_, _) => Task.FromResult(detailQueue.Dequeue()),
            loadImage: (id, _) => id == "img-2"
                ? img2Gate.Task
                : Task.FromResult<QuizImageData?>(new QuizImageData(id, "image/png", 60, 40, imgBytes[id])));

        await vm.LoadSnapshotAsync();
        var b1 = vm.Items[0].ImagePreview;
        Assert.That(b1, Is.Not.Null);

        var window = ShowWindow(vm);
        try
        {
            // Start Load A (blocks on img-2)
            var loadA = vm.LoadSnapshotAsync();
            // Start and complete Load B (binds img-3)
            await vm.LoadSnapshotAsync();

            Assert.That(b1!.PixelSize.Width, Is.EqualTo(60));
            var b3 = vm.Items[0].ImagePreview;
            Assert.That(b3, Is.Not.Null);

            // Unblock Load A: must be discarded as stale without replacing B3
            img2Gate.SetResult(new QuizImageData("img-2", "image/png", 60, 40, imgBytes["img-2"]));
            await loadA;
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            Assert.That(vm.Items, Has.Count.EqualTo(1));
            Assert.That(vm.Items[0].ImagePreview, Is.SameAs(b3));
            Assert.That(b3!.PixelSize.Width, Is.EqualTo(60));
            Assert.That(b1.PixelSize.Width, Is.EqualTo(60));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public async Task ViewModel_DisposeDuringItemsAssignment_DoesNotApplyRevisionAndKeepsBitmapValid()
    {
        var q1 = Guid.NewGuid();
        var png = AttemptAnswersWindowHelpers.CreatePngBytes(60, 40, new SKColor(30, 150, 90));
        var detail = CreateDetail([q1], new Dictionary<Guid, string> { [q1] = "img-1" });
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
        Assert.That(vm.Items[0].ImagePreview, Is.SameAs(observedBitmap));
        Assert.That(vm.ScoreText, Is.EqualTo("—"));
        Assert.That(observedBitmap!.PixelSize.Width, Is.EqualTo(60));
    }

    [AvaloniaTest]
    public void CorruptedImageBytes_FallsBackGracefully_WithoutError()
    {
        var q1 = Guid.NewGuid();
        var detail = CreateDetail([q1], new Dictionary<Guid, string> { [q1] = "corrupt" });
        using var vm = CreateViewModel(
            detail,
            new Dictionary<string, byte[]> { ["corrupt"] = [1, 2, 3, 4] });

        vm.LoadSnapshotAsync().GetAwaiter().GetResult();

        Assert.That(vm.HasError, Is.False);
        Assert.That(vm.Items, Has.Count.EqualTo(1));
        Assert.That(vm.Items[0].HasImagePreview, Is.False);
        Assert.That(vm.Items[0].ImagePreview, Is.Null);
    }

    [AvaloniaTest]
    public async Task OverlappingLoads_FifoCompletion_NewerLoadWinsAndKeepsIsLoadingUntilComplete()
    {
        var q1 = Guid.NewGuid();
        var detailA = CreateDetail([q1], new Dictionary<Guid, string> { [q1] = "img-a" });
        var detailB = CreateDetail([q1], new Dictionary<Guid, string> { [q1] = "img-b" });
        var detailQueue = new Queue<QuizAttemptDetail>([detailA, detailB]);

        var imgAGate = new TaskCompletionSource<QuizImageData?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var imgBGate = new TaskCompletionSource<QuizImageData?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var imgBytesA = AttemptAnswersWindowHelpers.CreatePngBytes(40, 40, new SKColor(200, 40, 40));
        var imgBytesB = AttemptAnswersWindowHelpers.CreatePngBytes(60, 40, new SKColor(40, 180, 90));

        using var vm = new QuizAttemptAnswersViewModel(
            CreateSummary(Guid.NewGuid()),
            (_, _) => Task.FromResult(detailQueue.Dequeue()),
            loadImage: (id, _) => id == "img-a" ? imgAGate.Task : imgBGate.Task);

        var loadA = vm.LoadSnapshotAsync();
        var loadB = vm.LoadSnapshotAsync();

        // Finish Load A first (FIFO) while Load B is still pending.
        imgAGate.SetResult(new QuizImageData("img-a", "image/png", 40, 40, imgBytesA));
        await loadA;

        Assert.That(vm.IsLoading, Is.True);
        Assert.That(vm.Items, Is.Empty);

        // Now finish Load B.
        imgBGate.SetResult(new QuizImageData("img-b", "image/png", 60, 40, imgBytesB));
        await loadB;

        Assert.That(vm.IsLoading, Is.False);
        Assert.That(vm.Items, Has.Count.EqualTo(1));
        Assert.That(vm.Items[0].ImageId, Is.EqualTo("img-b"));
        Assert.That(vm.Items[0].ImagePreview, Is.Not.Null);
        Assert.That(vm.Items[0].ImagePreview!.PixelSize.Width, Is.EqualTo(60));
    }

    private static QuizAttemptAnswersWindow ShowWindow(
        QuizAttemptAnswersViewModel vm,
        double width = 680,
        double height = 560)
    {
        var window = new QuizAttemptAnswersWindow
        {
            Width = width,
            Height = height,
            DataContext = vm
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static QuizAttemptAnswersViewModel CreateViewModel(
        QuizAttemptDetail detail,
        Dictionary<string, byte[]> images) =>
        new(
            CreateSummary(detail.Id),
            (_, _) => Task.FromResult(detail),
            loadImage: (id, _) => Task.FromResult<QuizImageData?>(
                images.TryGetValue(id, out var bytes)
                    ? new QuizImageData(id, "image/png", 100, 100, bytes)
                    : null));

    private static QuizAttemptSummary CreateSummary(Guid id) =>
        new(
            id,
            "Смирнова Анна",
            QuizAttemptStatus.Submitted,
            new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 11, 1, 9, 5, 0, TimeSpan.Zero),
            1,
            1);

    private static QuizAttemptDetail CreateDetail(
        IReadOnlyList<Guid> questionIds,
        IReadOnlyDictionary<Guid, string>? questionImageIds)
    {
        var questions = questionIds
            .Select((id, index) => new QuizSnapshotQuestion(
                id,
                $"Вопрос {index + 1}",
                QuestionType.OpenText,
                $"Ответ {index + 1}",
                []))
            .ToArray();
        var snapshot = new QuizSnapshot(Guid.NewGuid(), "Тест с картинками", "AAAA2B", questions);
        var submission = new QuizSubmission(
            questionIds.Select((id, index) => new SubmittedAnswer(id, null, $"Ответ {index + 1}")).ToArray());
        var grade = new QuizGrade(
            questionIds.Count,
            questionIds.Count,
            questionIds.Select(id => new QuestionGrade(id, true)).ToArray());

        return new QuizAttemptDetail(
            Guid.NewGuid(),
            JsonSerializer.Serialize(submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
            questionImageIds);
    }
}
