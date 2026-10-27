using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Tests.Views;

[TestFixture]
public sealed class PromptPasteTests
{
    [Test]
    public void Choose_ImageFile_WinsOverTextAndBitmap()
    {
        Assert.That(
            PromptPaste.Choose("/tmp/photo.png", "https://example.com/a.png", hasBitmap: true),
            Is.EqualTo(PromptPasteKind.ImageFile));
    }

    [Test]
    public void Choose_ProseText_WinsOverBitmap()
    {
        Assert.That(
            PromptPaste.Choose(null, "Ответ из Word", hasBitmap: true),
            Is.EqualTo(PromptPasteKind.Text));
    }

    [Test]
    public void Choose_Bitmap_WhenUrlTextAndBitmap_BrowserCopyImage()
    {
        Assert.That(
            PromptPaste.Choose(null, "https://cdn.example.com/pic.png", hasBitmap: true),
            Is.EqualTo(PromptPasteKind.Bitmap));
    }

    [Test]
    public void Choose_Bitmap_WhenWhitespaceTextAndBitmap()
    {
        Assert.That(
            PromptPaste.Choose(null, "  \t  ", hasBitmap: true),
            Is.EqualTo(PromptPasteKind.Bitmap));
    }

    [Test]
    public void Choose_Bitmap_WhenNoTextOrFile()
    {
        Assert.That(
            PromptPaste.Choose(null, null, hasBitmap: true),
            Is.EqualTo(PromptPasteKind.Bitmap));
    }

    [Test]
    public void Choose_UrlTextAlone_PastesAsText()
    {
        Assert.That(
            PromptPaste.Choose(null, "https://example.com/", hasBitmap: false),
            Is.EqualTo(PromptPasteKind.Text));
    }

    [Test]
    public void Choose_FallsBackToText_WhenNothingUsable()
    {
        Assert.That(
            PromptPaste.Choose(null, null, hasBitmap: false),
            Is.EqualTo(PromptPasteKind.Text));
    }

    [Test]
    public void TryGetImagePath_ReturnsNull_ForNullOrEmpty()
    {
        Assert.That(PromptPaste.TryGetImagePath(null), Is.Null);
        Assert.That(PromptPaste.TryGetImagePath([]), Is.Null);
    }

    [Test]
    public void IsSupportedImagePath_RecognizesKnownExtensions()
    {
        Assert.That(PromptPaste.IsSupportedImagePath("/a/b.PNG"), Is.True);
        Assert.That(PromptPaste.IsSupportedImagePath("/a/b.webp"), Is.True);
        Assert.That(PromptPaste.IsSupportedImagePath("/a/b.jpeg"), Is.True);
        Assert.That(PromptPaste.IsSupportedImagePath("/a/b.gif"), Is.True);
        Assert.That(PromptPaste.IsSupportedImagePath("/a/b.bmp"), Is.True);
        Assert.That(PromptPaste.IsSupportedImagePath(null), Is.False);
        Assert.That(PromptPaste.IsSupportedImagePath(""), Is.False);
        Assert.That(PromptPaste.IsSupportedImagePath("/a/b.pdf"), Is.False);
        Assert.That(PromptPaste.IsSupportedImagePath("/a/b.txt"), Is.False);
    }
}
