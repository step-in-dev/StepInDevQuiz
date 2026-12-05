using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Tests.Views;

[TestFixture]
public sealed class PromptFormattingTests
{
    [Test]
    public void ToggleInlineCode_EmptySelection_InsertsPlaceholderAndSelectsIt()
    {
        var result = PromptFormatting.ToggleInlineCode("Выведите ", 9, 9);

        Assert.That(result.Text, Is.EqualTo("Выведите `код`"));
        Assert.That(result.Text[result.SelectionStart..result.SelectionEnd], Is.EqualTo("код"));
    }

    [Test]
    public void ToggleInlineCode_SingleLineSelection_WrapsAndKeepsInnerSelection()
    {
        var result = PromptFormatting.ToggleInlineCode("Что выведет print(x)?", 12, 20);

        Assert.That(result.Text, Is.EqualTo("Что выведет `print(x)`?"));
        Assert.That(result.Text[result.SelectionStart..result.SelectionEnd], Is.EqualTo("print(x)"));
    }

    [Test]
    public void ToggleInlineCode_TwiceOnInnerSelection_RoundTrips()
    {
        const string source = "Что выведет print(x)?";
        var wrapped = PromptFormatting.ToggleInlineCode(source, 12, 20);

        var unwrapped = PromptFormatting.ToggleInlineCode(wrapped.Text, wrapped.SelectionStart, wrapped.SelectionEnd);

        Assert.That(unwrapped.Text, Is.EqualTo(source));
        Assert.That(unwrapped.Text[unwrapped.SelectionStart..unwrapped.SelectionEnd], Is.EqualTo("print(x)"));
    }

    [Test]
    public void ToggleInlineCode_SelectionIncludingBackticks_Unwraps()
    {
        var result = PromptFormatting.ToggleInlineCode("a `x + 1` b", 2, 9);

        Assert.That(result.Text, Is.EqualTo("a x + 1 b"));
        Assert.That(result.Text[result.SelectionStart..result.SelectionEnd], Is.EqualTo("x + 1"));
    }

    [Test]
    public void ToggleInlineCode_MultiLineSelection_PromotesToCodeBlock()
    {
        var result = PromptFormatting.ToggleInlineCode("a = 1\nb = 2", 0, 11);

        Assert.That(result.Text, Is.EqualTo("```\na = 1\nb = 2\n```"));
        Assert.That(result.Text[result.SelectionStart..result.SelectionEnd], Is.EqualTo("a = 1\nb = 2"));
    }

    [TestCase(3, 8, TestName = "ToggleInlineCode_ProseBetweenTwoSpans_WrapsInsteadOfMerging")]
    [TestCase(2, 9, TestName = "ToggleInlineCode_ProseBetweenTwoSpansWithTheirTicks_WrapsInsteadOfMerging")]
    public void ToggleInlineCode_ProseBetweenTwoSpans_WrapsInsteadOfMerging(int start, int end)
    {
        var result = PromptFormatting.ToggleInlineCode("`x` and `y`", start, end);

        Assert.That(result.Text, Is.Not.EqualTo("`x and y`"));
        Assert.That(result.Text, Is.EqualTo("`x`` and ``y`"));
    }

    [TestCase(7, 8)]
    [TestCase(6, 9)]
    public void ToggleInlineCode_SecondSpanOnLine_StillUnwraps(int start, int end)
    {
        var result = PromptFormatting.ToggleInlineCode("`a` b `c`", start, end);

        Assert.That(result.Text, Is.EqualTo("`a` b c"));
    }

    [TestCase(6, 6)]
    [TestCase(4, 9)]
    public void ToggleInlineCode_InsideCodeFence_LeavesTextUnchanged(int start, int end)
    {
        const string source = "```\nx = 1\n```";

        var result = PromptFormatting.ToggleInlineCode(source, start, end);

        Assert.That(result.Text, Is.EqualTo(source));
    }

    [Test]
    public void SelectionSpanningWholeCodeBlock_LeavesTextUnchanged()
    {
        const string source = "Дано:\n```python\nx = 1\n```\nОтвет:";

        var block = PromptFormatting.InsertCodeBlock(source, 0, source.Length, language: null);
        var inline = PromptFormatting.ToggleInlineCode(source, 0, source.Length);

        Assert.That(block.Text, Is.EqualTo(source));
        Assert.That(inline.Text, Is.EqualTo(source));
    }

    [TestCase("`a\r`b`", 0, 3, false)]
    [TestCase("`a\n`b`", 0, 3, false)]
    [TestCase("`a`\r`b`", 4, 6, true)]
    public void IsInlineCodeSpan_NeverPairsAcrossLineBreak(string source, int open, int close, bool expected)
    {
        Assert.That(PromptMarkdownSyntax.IsInlineCodeSpan(source, open, close), Is.EqualTo(expected));
    }

    [Test]
    public void SelectedLineWithItsBreakBeforeCodeBlock_IsStillFormatted()
    {
        const string source = "Дано:\n```\nx = 1\n```";

        var result = PromptFormatting.InsertCodeBlock(source, 0, 6, language: null);

        Assert.That(result.Text, Is.EqualTo("```\nДано:\n```\n```\nx = 1\n```"));
        Assert.That(result.Text[result.SelectionStart..result.SelectionEnd], Is.EqualTo("Дано:"));
    }

    [Test]
    public void InsertBlock_BeforeProseLine_SeparatesItWithBlankLine()
    {
        var result = PromptFormatting.InsertBlock("Дано:\nНайдите A | B", 5, "| X | Y |\n| --- | --- |");

        Assert.That(result.Text, Is.EqualTo("Дано:\n| X | Y |\n| --- | --- |\n\nНайдите A | B"));
        Assert.That(result.SelectionStart, Is.EqualTo(5 + 1 + "| X | Y |\n| --- | --- |".Length));
    }

    [TestCase("| A | B |\n| --- | --- |\n| 1 | 2 |\n", "| A | B |\n| --- | --- |\n| 1 | 2 |\n\n| X | Y |\n| --- | --- |")]
    [TestCase("| A | B |\n| --- | --- |\n| 1 | 2 |\nОтвет:", "| A | B |\n| --- | --- |\n| 1 | 2 |\n\n| X | Y |\n| --- | --- |\n\nОтвет:")]
    [TestCase("| A | B |\r\n| --- | --- |\r\n| 1 | 2 |\r\n", "| A | B |\r\n| --- | --- |\r\n| 1 | 2 |\r\n\n| X | Y |\n| --- | --- |")]
    public void InsertBlock_RightAfterTable_SeparatesTablesWithBlankLine(string source, string expected)
    {
        var at = source.EndsWith("Ответ:", StringComparison.Ordinal) ? source.Length - "Ответ:".Length : source.Length;

        var result = PromptFormatting.InsertBlock(source, at, "| X | Y |\n| --- | --- |");

        Assert.That(result.Text, Is.EqualTo(expected));
        Assert.That(result.Text[..result.SelectionStart], Does.EndWith("| X | Y |\n| --- | --- |"));
    }

    [TestCase("Дано:\n\nНайдите", "Дано:\n| X | Y |\n| --- | --- |\n\nНайдите")]
    [TestCase("Дано:", "Дано:\n| X | Y |\n| --- | --- |")]
    public void InsertBlock_BeforeBlankLineOrAtEnd_AddsNoExtraLine(string source, string expected)
    {
        var result = PromptFormatting.InsertBlock(source, 5, "| X | Y |\n| --- | --- |");

        Assert.That(result.Text, Is.EqualTo(expected));
    }

    [Test]
    public void InsertCodeBlock_SelectionInsideExistingFence_DoesNotNestFence()
    {
        const string source = "```python\nx = 1\ny = 2\n```";

        var result = PromptFormatting.InsertCodeBlock(source, 10, 21, language: null);

        Assert.That(result.Text, Is.EqualTo(source));
    }

    [Test]
    public void ToggleInlineCode_ClampsOutOfRangeAndReversedSelection()
    {
        var result = PromptFormatting.ToggleInlineCode("abc", 99, 1);

        Assert.That(result.Text, Is.EqualTo("a`bc`"));
        Assert.That(result.Text[result.SelectionStart..result.SelectionEnd], Is.EqualTo("bc"));
    }

    [TestCase("python", "```python\nкод\n```")]
    [TestCase("Pascal", "```pascal\nкод\n```")]
    [TestCase(null, "```\nкод\n```")]
    [TestCase("  ", "```\nкод\n```")]
    public void InsertCodeBlock_EmptyPrompt_UsesLanguageTagAndSelectsPlaceholder(string? language, string expected)
    {
        var result = PromptFormatting.InsertCodeBlock(string.Empty, 0, 0, language);

        Assert.That(result.Text, Is.EqualTo(expected));
        Assert.That(result.Text[result.SelectionStart..result.SelectionEnd], Is.EqualTo("код"));
    }

    [Test]
    public void InsertCodeBlock_InsideProseLine_PutsFencesOnOwnLines()
    {
        var result = PromptFormatting.InsertCodeBlock("Дано:print(1)Что выведет?", 5, 13, "python");

        Assert.That(result.Text, Is.EqualTo("Дано:\n```python\nprint(1)\n```\nЧто выведет?"));
        Assert.That(result.Text[result.SelectionStart..result.SelectionEnd], Is.EqualTo("print(1)"));
    }

    [Test]
    public void InsertCodeBlock_OnBlankLine_DoesNotAddExtraNewlines()
    {
        var result = PromptFormatting.InsertCodeBlock("Дано:\n\nЧто выведет?", 6, 6, null);

        Assert.That(result.Text, Is.EqualTo("Дано:\n```\nкод\n```\nЧто выведет?"));
    }

    [Test]
    public void InsertCodeBlock_SelectionWithOuterNewlines_StripsOneEachSide()
    {
        var result = PromptFormatting.InsertCodeBlock("x\nline\ny", 1, 7, null);

        Assert.That(result.Text, Is.EqualTo("x\n```\nline\n```\ny"));
    }

    [Test]
    public void InsertCodeBlock_CaretInsideExistingFence_LeavesTextUnchanged()
    {
        const string source = "```python\nprint(1)\n```";

        var result = PromptFormatting.InsertCodeBlock(source, 12, 12, "python");

        Assert.That(result.Text, Is.EqualTo(source));
        Assert.That(result.SelectionStart, Is.EqualTo(12));
    }

    [Test]
    public void ReplaceRangeWithBlock_EmptyPrompt_InsertsBlockAndPutsCaretAfterIt()
    {
        var result = PromptFormatting.ReplaceRangeWithBlock(string.Empty, 0, 0, "| A | B |");

        Assert.That(result.Text, Is.EqualTo("| A | B |"));
        Assert.That(result.SelectionStart, Is.EqualTo(result.Text.Length));
    }

    [Test]
    public void ReplaceRangeWithBlock_MidLine_SeparatesFollowingProseWithBlankLine()
    {
        var result = PromptFormatting.ReplaceRangeWithBlock("Дано:Найдите | сумму", 5, 5, "| A | B |\n| --- | --- |\n| 1 | 2 |");

        Assert.That(result.Text, Is.EqualTo("Дано:\n| A | B |\n| --- | --- |\n| 1 | 2 |\n\nНайдите | сумму"));
    }

    [Test]
    public void ReplaceRangeWithBlock_ExistingTableRange_ReplacesInPlace()
    {
        const string source = "Дано:\n| A | B |\n| --- | --- |\n| 1 | 2 |\nНайдите сумму.";
        var start = source.IndexOf("| A", StringComparison.Ordinal);
        var end = source.IndexOf("\nНайдите", StringComparison.Ordinal);

        var result = PromptFormatting.ReplaceRangeWithBlock(source, start, end, "| A | C |\n| --- | ---: |\n| 1 | 3 |");

        Assert.That(result.Text, Is.EqualTo("Дано:\n| A | C |\n| --- | ---: |\n| 1 | 3 |\nНайдите сумму."));
    }
}
