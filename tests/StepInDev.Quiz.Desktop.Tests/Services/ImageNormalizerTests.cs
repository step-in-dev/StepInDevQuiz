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
}
