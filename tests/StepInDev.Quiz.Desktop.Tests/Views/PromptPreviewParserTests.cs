using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Tests.Views;

[TestFixture]
public sealed class PromptPreviewParserTests
{
    [Test]
    public void Parse_PlainProse_IsOneParagraphWithoutRichFormatting()
    {
        var blocks = PromptPreviewParser.Parse("Сколько будет 2 + 2?");

        var paragraph = (PromptParagraphBlock)blocks.Single();
        Assert.That(paragraph.Runs, Is.EqualTo(new[] { new PromptInlineRun(false, "Сколько будет 2 + 2?") }));
        Assert.That(PromptPreviewParser.HasRichFormatting("Сколько будет 2 + 2?"), Is.False);
    }

    [Test]
    public void Parse_InlineCode_SplitsRuns()
    {
        var paragraph = (PromptParagraphBlock)PromptPreviewParser.Parse("Что выведет `print(x)`?").Single();

        Assert.That(paragraph.Runs, Is.EqualTo(new[]
        {
            new PromptInlineRun(false, "Что выведет "),
            new PromptInlineRun(true, "print(x)"),
            new PromptInlineRun(false, "?"),
        }));
        Assert.That(PromptPreviewParser.HasRichFormatting("Что выведет `print(x)`?"), Is.True);
    }

    [Test]
    public void Parse_InlineCode_DoesNotSpanLinesOrEmptyBackticks()
    {
        var paragraph = (PromptParagraphBlock)PromptPreviewParser.Parse("a `b\nc d ``").Single();

        Assert.That(paragraph.Runs.Any(static run => run.IsCode), Is.False);
    }

    [TestCase("python", "python")]
    [TestCase("Pascal", "pascal")]
    [TestCase("", null)]
    public void Parse_FencedCode_KeepsLanguageAndSurroundingProse(string tag, string? expectedLanguage)
    {
        var blocks = PromptPreviewParser.Parse($"Read this:\n```{tag}\nprint(2 < 3)\nx = 1\n```\nWhat is printed?");

        Assert.That(blocks, Has.Count.EqualTo(3));
        Assert.That(((PromptParagraphBlock)blocks[0]).Runs.Single().Text, Is.EqualTo("Read this:"));
        var code = (PromptCodeBlock)blocks[1];
        Assert.That(code.Code, Is.EqualTo("print(2 < 3)\nx = 1"));
        Assert.That(code.Language, Is.EqualTo(expectedLanguage));
        Assert.That(((PromptParagraphBlock)blocks[2]).Runs.Single().Text, Is.EqualTo("What is printed?"));
    }

    [Test]
    public void Parse_UnclosedFence_StaysPlainText()
    {
        var blocks = PromptPreviewParser.Parse("```python\nprint(1)");

        var paragraph = (PromptParagraphBlock)blocks.Single();
        Assert.That(paragraph.Runs.Single().Text, Is.EqualTo("```python\nprint(1)"));
    }

    [Test]
    public void Parse_Table_WithAlignmentsRowHeadersAndInlineCode()
    {
        var blocks = PromptPreviewParser.Parse(
            "Дано:\n|  | `x` | Итог |\n| --- | :---: | ---: |\n| Петя | `a \\| b` | 1 \\| 2 |\nНайдите.");

        Assert.That(blocks, Has.Count.EqualTo(3));
        var table = (PromptTableBlock)blocks[1];
        Assert.That(table.HasRowHeaders, Is.True);
        Assert.That(table.Alignments, Is.EqualTo(new[]
        {
            QuizDocxTableAlignment.Left,
            QuizDocxTableAlignment.Center,
            QuizDocxTableAlignment.Right,
        }));
        Assert.That(table.Headers[1].Single(), Is.EqualTo(new PromptInlineRun(true, "x")));
        Assert.That(table.Rows.Single()[1].Single(), Is.EqualTo(new PromptInlineRun(true, "a \\| b")));
        Assert.That(table.Rows.Single()[2].Single(), Is.EqualTo(new PromptInlineRun(false, "1 | 2")));
    }

    [Test]
    public void Parse_TableRowsWithMissingCells_ArePaddedToHeaderCount()
    {
        var table = (PromptTableBlock)PromptPreviewParser.Parse("| A | B | C |\n| --- | --- | --- |\n| 1 |").Single();

        Assert.That(table.Rows.Single(), Has.Count.EqualTo(3));
    }

    [Test]
    public void Parse_TableInsideFence_IsCode()
    {
        var code = (PromptCodeBlock)PromptPreviewParser.Parse("```\n| A | B |\n| --- | --- |\n| 1 | 2 |\n```").Single();

        Assert.That(code.Code, Does.StartWith("| A | B |"));
    }

    [Test]
    public void Parse_EmptyPrompt_HasNoBlocks()
    {
        Assert.That(PromptPreviewParser.Parse("  \n "), Is.Empty);
        Assert.That(PromptPreviewParser.Parse(null), Is.Empty);
    }

    [TestCase("python", "Python")]
    [TestCase("PY", "Python")]
    [TestCase("pascalabc", "Pascal")]
    [TestCase("pas", "Pascal")]
    [TestCase("cpp", "None")]
    [TestCase(null, "None")]
    public void ResolveLanguage_RecognizesPlayerTags(string? tag, string expected)
    {
        Assert.That(PromptCodeHighlighter.ResolveLanguage(tag).ToString(), Is.EqualTo(expected));
    }

    [Test]
    public void Tokenize_Python_KeywordsStringsAndComments()
    {
        var tokens = PromptCodeHighlighter.Tokenize("def f(x):  # note\n    return f\"{x}\" + '''a\nb''' + rb'z'", PromptCodeLanguage.Python);

        Assert.That(Kinds(tokens, PromptCodeTokenKind.Keyword), Is.EqualTo("def|return"));
        Assert.That(Kinds(tokens, PromptCodeTokenKind.Comment), Is.EqualTo("# note"));
        Assert.That(Kinds(tokens, PromptCodeTokenKind.String), Is.EqualTo("f\"{x}\"|'''a\nb'''|rb'z'"));
        Assert.That(string.Concat(tokens.Select(static token => token.Text)), Does.StartWith("def f(x):"));
    }

    [Test]
    public void Tokenize_Python_IdentifierEndingInPrefixLetterIsNotAString()
    {
        var tokens = PromptCodeHighlighter.Tokenize("elif x", PromptCodeLanguage.Python);

        Assert.That(Kinds(tokens, PromptCodeTokenKind.Keyword), Is.EqualTo("elif"));
        Assert.That(Kinds(tokens, PromptCodeTokenKind.String), Is.Empty);
    }

    [Test]
    public void Tokenize_Pascal_CaseInsensitiveKeywordsAndAllCommentForms()
    {
        var tokens = PromptCodeHighlighter.Tokenize(
            "BEGIN // a\n{ b } (* c *) writeln('it''s'); End.",
            PromptCodeLanguage.Pascal);

        Assert.That(Kinds(tokens, PromptCodeTokenKind.Keyword), Is.EqualTo("BEGIN|End"));
        Assert.That(Kinds(tokens, PromptCodeTokenKind.Comment), Is.EqualTo("// a|{ b }|(* c *)"));
        Assert.That(Kinds(tokens, PromptCodeTokenKind.String), Is.EqualTo("'it''s'"));
    }

    [Test]
    public void Tokenize_UnknownLanguage_IsPlainText()
    {
        var tokens = PromptCodeHighlighter.Tokenize("if x: return", PromptCodeLanguage.None);

        Assert.That(tokens, Is.EqualTo(new[] { new PromptCodeToken(PromptCodeTokenKind.Text, "if x: return") }));
    }

    [Test]
    public void TokenizeByLine_SplitsMultiLineTokensAndKeepsEmptyLines()
    {
        var lines = PromptCodeHighlighter.TokenizeByLine("'''a\nb'''\n\nx", PromptCodeLanguage.Python);

        Assert.That(lines, Has.Count.EqualTo(4));
        Assert.That(lines[0].Single(), Is.EqualTo(new PromptCodeToken(PromptCodeTokenKind.String, "'''a")));
        Assert.That(lines[1].Single(), Is.EqualTo(new PromptCodeToken(PromptCodeTokenKind.String, "b'''")));
        Assert.That(lines[2], Is.Empty);
    }

    private static string Kinds(IEnumerable<PromptCodeToken> tokens, PromptCodeTokenKind kind) =>
        string.Join('|', tokens.Where(token => token.Kind == kind).Select(static token => token.Text));
}
