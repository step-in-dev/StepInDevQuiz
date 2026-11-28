using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizDocxPlainTextTests
{
    private static readonly string[] MixedProseLines =
    [
        "Look at this:",
        "x = 1",
        "y = 2",
        "What is y?"
    ];

    private static readonly string[] BrokenFenceLines = ["broken  fence"];
    private static readonly string[] PrefixedMultiline = ["А. first", "second"];

    [Test]
    public void Parse_Fence_EmitsCodeLinesWithoutMarkers()
    {
        var lines = QuizDocxPlainText.Parse("What does this print?\n```\na = 2\nprint(a + 2)\n```");

        Assert.That(lines, Has.Count.EqualTo(3));
        Assert.That(lines[0].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.Text, "What does this print?")
        }));
        Assert.That(lines[1].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, "a = 2")
        }));
        Assert.That(lines[2].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, "print(a + 2)")
        }));
    }

    [Test]
    public void Parse_InlineBackticks_BecomeInlineCodeWithoutMarkers()
    {
        var lines = QuizDocxPlainText.Parse("Use `print(x)` here");

        Assert.That(lines, Has.Count.EqualTo(1));
        Assert.That(lines[0].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.Text, "Use "),
            new QuizDocxSegment(QuizDocxSegmentKind.InlineCode, "print(x)"),
            new QuizDocxSegment(QuizDocxSegmentKind.Text, " here")
        }));
    }

    [Test]
    public void Parse_MixedProseFenceAndTrailingSentence()
    {
        var lines = QuizDocxPlainText.Parse("Look at this:\n```python\nx = 1\ny = 2\n```\nWhat is y?");

        Assert.That(FlattenLines(lines), Is.EqualTo(MixedProseLines));
        Assert.That(lines[1].Segments[0].Kind, Is.EqualTo(QuizDocxSegmentKind.CodeLine));
        Assert.That(lines[2].Segments[0].Kind, Is.EqualTo(QuizDocxSegmentKind.CodeLine));
        Assert.That(lines[3].Segments[0].Kind, Is.EqualTo(QuizDocxSegmentKind.Text));
    }

    [Test]
    public void Parse_MixedProseFenceWithSpacedLanguageTag()
    {
        var lines = QuizDocxPlainText.Parse("Look at this:\n``` python\nx = 1\ny = 2\n```\nWhat is y?");

        Assert.That(FlattenLines(lines), Is.EqualTo(MixedProseLines));
        Assert.That(lines[1].Segments[0].Kind, Is.EqualTo(QuizDocxSegmentKind.CodeLine));
        Assert.That(lines[2].Segments[0].Kind, Is.EqualTo(QuizDocxSegmentKind.CodeLine));
        Assert.That(lines[3].Segments[0].Kind, Is.EqualTo(QuizDocxSegmentKind.Text));
    }

    [Test]
    public void Parse_LineNumbers_NumbersMultilineBlocksAndLeavesSingleLinePlain()
    {
        var numbered = QuizDocxPlainText.Parse("```\na = 1\n\nb = 2\n```", lineNumbers: true);

        Assert.That(numbered, Has.Count.EqualTo(3));
        Assert.That(numbered[0].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLineNumber, "1  "),
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, "a = 1")
        }));
        Assert.That(numbered[1].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLineNumber, "2  "),
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, string.Empty)
        }));
        Assert.That(numbered[2].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLineNumber, "3  "),
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, "b = 2")
        }));

        var single = QuizDocxPlainText.Parse("```\nprint(1)\n```", lineNumbers: true);
        Assert.That(single, Has.Count.EqualTo(1));
        Assert.That(single[0].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, "print(1)")
        }));
    }

    [Test]
    public void Parse_RemovesUnmatchedFenceMarkersFromText()
    {
        var lines = QuizDocxPlainText.Parse("broken ``` fence");

        Assert.That(FlattenLines(lines), Is.EqualTo(BrokenFenceLines));
    }

    [Test]
    public void PrefixedLines_ExpandsMultilineBody()
    {
        var lines = QuizDocxPlainText.PrefixedLines("А.", "first\nsecond");

        Assert.That(FlattenLines(lines), Is.EqualTo(PrefixedMultiline));
    }

    [Test]
    public void PrefixedLines_KeepsInlineCodeAfterPrefix()
    {
        var lines = QuizDocxPlainText.PrefixedLines("А.", "`4`");

        Assert.That(lines, Has.Count.EqualTo(1));
        Assert.That(lines[0].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.Text, "А. "),
            new QuizDocxSegment(QuizDocxSegmentKind.InlineCode, "4")
        }));
    }

    [Test]
    public void PrefixedLines_PutsPrefixOnOwnLineWhenBodyStartsWithFence()
    {
        var lines = QuizDocxPlainText.PrefixedLines("А.", "```\nif is_free_right():\nmove_right()\n```");

        Assert.That(lines, Has.Count.EqualTo(3));
        Assert.That(lines[0].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.Text, "А. ")
        }));
        Assert.That(lines[1].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, "if is_free_right():")
        }));
        Assert.That(lines[2].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, "move_right()")
        }));
    }

    private static string[] FlattenLines(IReadOnlyList<QuizDocxLine> lines) =>
        lines.Select(QuizDocxPlainText.Flatten).ToArray();
}
