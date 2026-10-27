using SkiaSharp;
using StepInDev.Quiz.Desktop.Services;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Services;

[TestFixture]
public sealed class ImageNormalizerTests
{
    [Test]
    public void EnsureSourceFileSize_RejectsEmptyAndOversized()
    {
        Assert.That(
            Assert.Throws<InvalidQuizException>(() => ImageNormalizer.EnsureSourceFileSize(0))!.Message,
            Does.Contain("пустое"));
        Assert.That(
            Assert.Throws<InvalidQuizException>(() =>
                ImageNormalizer.EnsureSourceFileSize(ImageNormalizer.MaxSourceBytes + 1))!.Message,
            Does.Contain("большой"));
    }

    [Test]
    public void Normalize_AcceptsTinyPngAndProducesPngUnderLongEdge()
    {
        var png = CreateSolidPng(32, 24);

        var normalized = ImageNormalizer.Normalize(png);

        using var data = SKData.CreateCopy(normalized);
        using var codec = SKCodec.Create(data);
        Assert.That(codec, Is.Not.Null);
        Assert.That(codec!.Info.Width, Is.LessThanOrEqualTo(ImageNormalizer.MaxLongEdgePx));
        Assert.That(codec.Info.Height, Is.LessThanOrEqualTo(ImageNormalizer.MaxLongEdgePx));
        Assert.That(normalized[0], Is.EqualTo(0x89));
    }

    [Test]
    public void Normalize_ScalesLongEdgeToMax()
    {
        var png = CreateSolidPng(3200, 100);

        var normalized = ImageNormalizer.Normalize(png);

        using var data = SKData.CreateCopy(normalized);
        using var codec = SKCodec.Create(data);
        Assert.That(codec, Is.Not.Null);
        Assert.That(Math.Max(codec!.Info.Width, codec.Info.Height), Is.EqualTo(ImageNormalizer.MaxLongEdgePx));
    }

    [Test]
    public void Normalize_EncodesOpaqueJpegSourceAsJpeg()
    {
        var jpeg = CreateSolidJpeg(64, 48);

        var normalized = ImageNormalizer.Normalize(jpeg);

        Assert.That(normalized[0], Is.EqualTo(0xFF));
        Assert.That(normalized[1], Is.EqualTo(0xD8));
    }

    [Test]
    public void Normalize_RejectsOversizedSourceBytes()
    {
        var oversized = new byte[ImageNormalizer.MaxSourceBytes + 1];
        oversized[0] = 0x89;
        oversized[1] = 0x50;

        var ex = Assert.Throws<InvalidQuizException>(() => ImageNormalizer.Normalize(oversized));
        Assert.That(ex!.Message, Does.Contain("большой"));
    }

    [Test]
    public void Normalize_RejectsHugeIntrinsicDimensions()
    {
        var huge = CreateSolidPng(ImageNormalizer.MaxSourceEdgePixels + 1, 8);

        var ex = Assert.Throws<InvalidQuizException>(() => ImageNormalizer.Normalize(huge));
        Assert.That(ex!.Message, Does.Contain($"{ImageNormalizer.MaxSourceEdgePixels}"));
    }

    [Test]
    public void Normalize_RejectsExcessivePixelCount()
    {
        // Both edges under the max, product over MaxSourcePixels (≈12 MP).
        var wide = CreateSolidPng(4000, 4000);

        var ex = Assert.Throws<InvalidQuizException>(() => ImageNormalizer.Normalize(wide));
        Assert.That(ex!.Message, Does.Contain("пикселей"));
    }

    [Test]
    public void Normalize_AcceptsNearLimitPhonePhotoSize()
    {
        // Typical ~12 MP phone frame still under MaxSourcePixels after edge check.
        var photo = CreateSolidPng(4000, 3000);

        var normalized = ImageNormalizer.Normalize(photo);

        using var data = SKData.CreateCopy(normalized);
        using var codec = SKCodec.Create(data);
        Assert.That(Math.Max(codec!.Info.Width, codec.Info.Height), Is.EqualTo(ImageNormalizer.MaxLongEdgePx));
    }

    [Test]
    public void Normalize_FallsBackToJpegWhenOpaquePngExceedsMaxBytes()
    {
        var noisy = CreateNoisyOpaquePng(1600, 1200);

        using (var sourceBitmap = SKBitmap.Decode(noisy))
        using (var image = SKImage.FromBitmap(sourceBitmap))
        using (var pngData = image.Encode(SKEncodedImageFormat.Png, 100))
        {
            Assert.That(pngData, Is.Not.Null);
            Assert.That(pngData!.Size, Is.GreaterThan(QuizLimits.MaxImageBytes));
        }

        var normalized = ImageNormalizer.Normalize(noisy);

        Assert.That(normalized[0], Is.EqualTo(0xFF));
        Assert.That(normalized[1], Is.EqualTo(0xD8));
        Assert.That(normalized.Length, Is.LessThanOrEqualTo(QuizLimits.MaxImageBytes));
    }

    [Test]
    public void Normalize_RejectsTransparentPngThatExceedsMaxBytes_WithoutJpegFallback()
    {
        var noisy = CreateNoisyTransparentPng(1600, 1200);

        using (var sourceBitmap = SKBitmap.Decode(noisy))
        using (var image = SKImage.FromBitmap(sourceBitmap))
        using (var pngData = image.Encode(SKEncodedImageFormat.Png, 100))
        {
            Assert.That(pngData, Is.Not.Null);
            Assert.That(pngData!.Size, Is.GreaterThan(QuizLimits.MaxImageBytes));
        }

        var ex = Assert.Throws<InvalidQuizException>(() => ImageNormalizer.Normalize(noisy));
        Assert.That(ex!.Message, Does.Contain("2 МБ"));
    }

    private static byte[] CreateSolidPng(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Red);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static byte[] CreateSolidJpeg(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Blue);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    private static byte[] CreateNoisyOpaquePng(int width, int height) =>
        CreateNoisyPng(width, height, transparent: false);

    private static byte[] CreateNoisyTransparentPng(int width, int height) =>
        CreateNoisyPng(width, height, transparent: true);

    private static byte[] CreateNoisyPng(int width, int height, bool transparent)
    {
        var alphaType = transparent ? SKAlphaType.Unpremul : SKAlphaType.Opaque;
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, alphaType);
        var pixels = bitmap.Pixels;
        // Full-entropy RGB — PNG stays near raw size (>2 MB at 1600×1200); JPEG compresses easily.
        uint state = 0xC0FFEEu;
        for (var i = 0; i < pixels.Length; i++)
        {
            state = state * 1664525u + 1013904223u;
            var r = (byte)(state >> 16);
            state = state * 1664525u + 1013904223u;
            var g = (byte)(state >> 16);
            state = state * 1664525u + 1013904223u;
            var b = (byte)(state >> 16);
            var a = transparent ? (byte)(128 + (state & 0x7F)) : (byte)255;
            pixels[i] = new SKColor(r, g, b, a);
        }

        bitmap.Pixels = pixels;
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
