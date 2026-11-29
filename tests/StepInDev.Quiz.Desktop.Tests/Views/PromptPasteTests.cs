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

    [Test]
    public void TryConvertTsvToMarkdownTable_ConvertsExcelCrLfPaste()
    {
        Assert.That(
            PromptPaste.TryConvertTsvToMarkdownTable("A\tB\r\n1\t2\r\n"),
            Is.EqualTo("| A | B |\n| --- | --- |\n| 1 | 2 |\n"));
    }

    [Test]
    public void TryConvertTsvToMarkdownTable_AllowsBlankTopLeftSpreadsheetFragment()
    {
        Assert.That(
            PromptPaste.TryConvertTsvToMarkdownTable("\tA\tB\n1\t10\t20"),
            Is.EqualTo("|  | A | B |\n| --- | --- | --- |\n| 1 | 10 | 20 |\n"));
    }

    [Test]
    public void TryConvertTsvToMarkdownTable_EscapesPipesOutsideBackticks()
    {
        Assert.That(
            PromptPaste.TryConvertTsvToMarkdownTable("Op\tSample\nor\ta|b\ncode\t`a|b`"),
            Is.EqualTo("| Op | Sample |\n| --- | --- |\n| or | a\\|b |\n| code | `a|b` |\n"));
    }

    [Test]
    public void TryConvertTsvToMarkdownTable_RejectsSingleRowSingleColumnRaggedAndTabIndentedCode()
    {
        Assert.That(PromptPaste.TryConvertTsvToMarkdownTable("A\tB"), Is.Null);
        Assert.That(PromptPaste.TryConvertTsvToMarkdownTable("A\nB"), Is.Null);
        Assert.That(PromptPaste.TryConvertTsvToMarkdownTable("A\tB\n1\t2\t3"), Is.Null);
        Assert.That(PromptPaste.TryConvertTsvToMarkdownTable("\tif x:\n\treturn 1"), Is.Null);
        Assert.That(PromptPaste.TryConvertTsvToMarkdownTable("A\tB\n\n1\t2"), Is.Null);
    }

    [Test]
    public void WrapMarkdownTableForInsertion_PutsTableOnOwnLines()
    {
        const string table = "| A | B |\n| --- | --- |\n| 1 | 2 |\n";
        const string lead = "Дана таблица:";
        const string trail = "Какое значение у A | B?";

        Assert.That(
            PromptPaste.WrapMarkdownTableForInsertion(table, lead, lead.Length, lead.Length),
            Is.EqualTo("\n" + table));
        Assert.That(
            PromptPaste.WrapMarkdownTableForInsertion(
                table,
                lead + trail,
                lead.Length,
                lead.Length),
            Is.EqualTo("\n" + table + "\n"));
        Assert.That(
            PromptPaste.WrapMarkdownTableForInsertion(table, string.Empty, 0, 0),
            Is.EqualTo(table));
        Assert.That(
            PromptPaste.WrapMarkdownTableForInsertion(table, "Look:\n", 6, 6),
            Is.EqualTo(table));
    }

    [Test]
    public void IsInsideCodeFence_TreatsFenceLinesAsInside()
    {
        const string text = "before\n```python\nx = 1\n```\nafter";
        Assert.That(PromptPaste.IsInsideCodeFence(text, 0), Is.False);
        Assert.That(PromptPaste.IsInsideCodeFence(text, "before\n".Length), Is.True);
        Assert.That(PromptPaste.IsInsideCodeFence(text, "before\n```python".Length), Is.True);
        Assert.That(PromptPaste.IsInsideCodeFence(text, "before\n```python\n".Length), Is.True);
        Assert.That(PromptPaste.IsInsideCodeFence(text, "before\n```python\nx = 1".Length), Is.True);
        Assert.That(PromptPaste.IsInsideCodeFence(text, "before\n```python\nx = 1\n".Length), Is.True);
        Assert.That(PromptPaste.IsInsideCodeFence(text, text.Length), Is.False);
        Assert.That(PromptPaste.IsInsideCodeFence("```python\nx\n```", 0), Is.True);
        Assert.That(PromptPaste.IsInsideCodeFence(null, 1), Is.False);
    }
}
