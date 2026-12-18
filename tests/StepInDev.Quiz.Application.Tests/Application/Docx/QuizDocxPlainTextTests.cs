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
    private static readonly string[] DisabledPipeTableLines = ["| A | B |", "| --- | --- |", "| 1 | 0 |"];
    private static readonly string[] HeaderWithoutBodyLines = ["| A | B |", "| --- | --- |"];
    private static readonly string[] OneColumnPipeLines = ["| A |", "| --- |", "| 1 |"];
    private static readonly string[] MismatchedPipeTableLines =
    [
        "| A | B | C |",
        "| --- | --- |",
        "| 1 | 2 | 3 |"
    ];
    private static readonly string[] PipesInsideFenceLines =
    [
        "before",
        "| A | B |",
        "| --- | --- |",
        "| 1 | 0 |",
        "after"
    ];
    private static readonly string[] TableThenProseLines = [string.Empty, "Not a table"];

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

    [Test]
    public void Parse_PipeRows_StayTextWhenTablesDisabled()
    {
        var source = "| A | B |\n| --- | --- |\n| 1 | 0 |";
        var lines = QuizDocxPlainText.Parse(source);

        Assert.That(FlattenLines(lines), Is.EqualTo(DisabledPipeTableLines));
        Assert.That(lines.All(line => line.Table is null), Is.True);
    }

    [Test]
    public void Parse_WrappedPipeTable_WhenTablesEnabled()
    {
        var lines = QuizDocxPlainText.Parse("| A | B |\n| --- | --- |\n| 1 | 0 |", tables: true);

        Assert.That(lines, Has.Count.EqualTo(1));
        var table = lines[0].Table!;
        Assert.That(table.Alignments, Is.EqualTo(new[]
        {
            QuizDocxTableAlignment.Left,
            QuizDocxTableAlignment.Left
        }));
        Assert.That(CellText(table.Headers[0]), Is.EqualTo("A"));
        Assert.That(CellText(table.Headers[1]), Is.EqualTo("B"));
        Assert.That(CellText(table.Rows[0][0]), Is.EqualTo("1"));
        Assert.That(CellText(table.Rows[0][1]), Is.EqualTo("0"));
    }

    [Test]
    public void Parse_Wrapped2DGrid_EmptyTopLeftHeader()
    {
        var lines = QuizDocxPlainText.Parse(
            "| | A | B |\n| :---: | ---: | ---: |\n| 1 | 2 | 5 |",
            tables: true);

        Assert.That(lines, Has.Count.EqualTo(1));
        var table = lines[0].Table!;
        Assert.That(table.Alignments, Is.EqualTo(new[]
        {
            QuizDocxTableAlignment.Center,
            QuizDocxTableAlignment.Right,
            QuizDocxTableAlignment.Right
        }));
        Assert.That(CellText(table.Headers[0]), Is.EqualTo(string.Empty));
        Assert.That(CellText(table.Headers[1]), Is.EqualTo("A"));
        Assert.That(CellText(table.Headers[2]), Is.EqualTo("B"));
        Assert.That(CellText(table.Rows[0][0]), Is.EqualTo("1"));
        Assert.That(CellText(table.Rows[0][1]), Is.EqualTo("2"));
        Assert.That(CellText(table.Rows[0][2]), Is.EqualTo("5"));
    }

    [Test]
    public void Parse_SingleDataColumnGrid_EmptyTopLeftHeader()
    {
        var lines = QuizDocxPlainText.Parse("| | A |\n| :---: | ---: |\n| 1 | 2 |", tables: true);

        Assert.That(lines, Has.Count.EqualTo(1));
        var table = lines[0].Table!;
        Assert.That(table.Alignments, Is.EqualTo(new[]
        {
            QuizDocxTableAlignment.Center,
            QuizDocxTableAlignment.Right
        }));
        Assert.That(CellText(table.Headers[0]), Is.EqualTo(string.Empty));
        Assert.That(CellText(table.Headers[1]), Is.EqualTo("A"));
        Assert.That(CellText(table.Rows[0][0]), Is.EqualTo("1"));
        Assert.That(CellText(table.Rows[0][1]), Is.EqualTo("2"));
    }

    [Test]
    public void Parse_PastedSheet_SpaceInEmptyCorner()
    {
        var lines = QuizDocxPlainText.Parse(
            "|  | A | B |\n| --- | --- | --- |\n| 1 | 10 | 20 |",
            tables: true);

        Assert.That(lines, Has.Count.EqualTo(1));
        var table = lines[0].Table!;
        Assert.That(CellText(table.Headers[0]), Is.EqualTo(string.Empty));
        Assert.That(CellText(table.Headers[1]), Is.EqualTo("A"));
        Assert.That(CellText(table.Headers[2]), Is.EqualTo("B"));
        Assert.That(CellText(table.Rows[0][0]), Is.EqualTo("1"));
        Assert.That(CellText(table.Rows[0][1]), Is.EqualTo("10"));
        Assert.That(CellText(table.Rows[0][2]), Is.EqualTo("20"));
    }

    [Test]
    public void Parse_TableAlignmentsAndUnwrappedPipes()
    {
        var lines = QuizDocxPlainText.Parse(
            "A | B | C\n:--- | :---: | ---:\nleft | mid | right",
            tables: true);

        var table = lines[0].Table!;
        Assert.That(table.Alignments, Is.EqualTo(new[]
        {
            QuizDocxTableAlignment.Left,
            QuizDocxTableAlignment.Center,
            QuizDocxTableAlignment.Right
        }));
        Assert.That(CellText(table.Rows[0][0]), Is.EqualTo("left"));
        Assert.That(CellText(table.Rows[0][1]), Is.EqualTo("mid"));
        Assert.That(CellText(table.Rows[0][2]), Is.EqualTo("right"));
    }

    [Test]
    public void Parse_TableCells_InlineCodeAndEscapedPipes()
    {
        var lines = QuizDocxPlainText.Parse(
            "| Col | Formula |\n| --- | --- |\n| A1 | `=A1+B1` |\n| a\\|b | x |",
            tables: true);

        var table = lines[0].Table!;
        Assert.That(table.Rows[0][1].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.InlineCode, "=A1+B1")
        }));
        Assert.That(table.Rows[1][0].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.Text, "a|b")
        }));
    }

    [Test]
    public void Parse_TableCells_PipeInsideInlineBackticksDoesNotSplit()
    {
        var lines = QuizDocxPlainText.Parse(
            "| Op | Sample |\n| --- | --- |\n| or | `a | b` |",
            tables: true);

        Assert.That(CellText(lines[0].Table!.Rows[0][1]), Is.EqualTo("a | b"));
        Assert.That(lines[0].Table!.Rows[0][1].Segments, Is.EqualTo(new[]
        {
            new QuizDocxSegment(QuizDocxSegmentKind.InlineCode, "a | b")
        }));
    }

    [Test]
    public void Parse_TableRows_PadMissingAndDropExtraCells()
    {
        var lines = QuizDocxPlainText.Parse(
            "| A | B | C |\n| --- | --- | --- |\n| 1 | 2 |\n| 3 | 4 | 5 | 6 |",
            tables: true);

        var table = lines[0].Table!;
        Assert.That(table.Rows, Has.Count.EqualTo(2));
        Assert.That(table.Rows[0], Has.Count.EqualTo(3));
        Assert.That(CellText(table.Rows[0][2]), Is.EqualTo(string.Empty));
        Assert.That(table.Rows[1], Has.Count.EqualTo(3));
        Assert.That(CellText(table.Rows[1][2]), Is.EqualTo("5"));
    }

    [Test]
    public void Parse_RejectedTables_StayOrdinaryText()
    {
        Assert.That(
            FlattenLines(QuizDocxPlainText.Parse("| A | B |\n| --- | --- |", tables: true)),
            Is.EqualTo(HeaderWithoutBodyLines));
        Assert.That(
            FlattenLines(QuizDocxPlainText.Parse("| A |\n| --- |\n| 1 |", tables: true)),
            Is.EqualTo(OneColumnPipeLines));
        Assert.That(
            FlattenLines(QuizDocxPlainText.Parse(
                "| A | B | C |\n| --- | --- |\n| 1 | 2 | 3 |",
                tables: true)),
            Is.EqualTo(MismatchedPipeTableLines));
    }

    [Test]
    public void Parse_PipesInsideFence_StayCodeWhenTablesEnabled()
    {
        var lines = QuizDocxPlainText.Parse(
            "before\n```\n| A | B |\n| --- | --- |\n| 1 | 0 |\n```\nafter",
            tables: true);

        Assert.That(FlattenLines(lines), Is.EqualTo(PipesInsideFenceLines));
        Assert.That(lines[1].Segments[0].Kind, Is.EqualTo(QuizDocxSegmentKind.CodeLine));
        Assert.That(lines.All(line => line.Table is null), Is.True);
    }

    [Test]
    public void Parse_TableAroundProse_WithCrLf()
    {
        var lines = QuizDocxPlainText.Parse(
            "Look:\r\n| A | B |\r\n| --- | --- |\r\n| 1 | 0 |\r\nWhat is A?",
            tables: true);

        Assert.That(lines, Has.Count.EqualTo(3));
        Assert.That(QuizDocxPlainText.Flatten(lines[0]), Is.EqualTo("Look:"));
        Assert.That(lines[1].Table, Is.Not.Null);
        Assert.That(QuizDocxPlainText.Flatten(lines[2]), Is.EqualTo("What is A?"));
    }

    [Test]
    public void Parse_BlankLineStopsTableBody()
    {
        var lines = QuizDocxPlainText.Parse(
            "| A | B |\n| --- | --- |\n| 1 | 0 |\n\nNot a table",
            tables: true);

        Assert.That(lines[0].Table, Is.Not.Null);
        Assert.That(FlattenLines(lines.Skip(1).ToList()), Is.EqualTo(TableThenProseLines));
    }

    [Test]
    public void Parse_TableCells_KeepLeftoverFenceMarkers()
    {
        var lines = QuizDocxPlainText.Parse(
            "| ticks | x |\n| --- | --- |\n| ``` | keep |",
            tables: true);

        Assert.That(CellText(lines[0].Table!.Rows[0][0]), Is.EqualTo("```"));
        Assert.That(CellText(lines[0].Table!.Rows[0][1]), Is.EqualTo("keep"));
    }

    [Test]
    public void Parse_NextSentenceWithPipe_BecomesBodyRowWithoutBlankLine()
    {
        var lines = QuizDocxPlainText.Parse(
            "| A | B |\n| --- | --- |\n| 0 | 0 |\nКакое значение у A | B при A=1?",
            tables: true);

        var table = lines[0].Table!;
        Assert.That(table.Rows, Has.Count.EqualTo(2));
        Assert.That(CellText(table.Rows[1][0]), Is.EqualTo("Какое значение у A"));
        Assert.That(CellText(table.Rows[1][1]), Is.EqualTo("B при A=1?"));
        Assert.That(lines, Has.Count.EqualTo(1));
    }

    [Test]
    public void Parse_BlankLineKeepsFollowingSentenceWithPipe()
    {
        var lines = QuizDocxPlainText.Parse(
            "| A | B |\n| --- | --- |\n| 0 | 0 |\n\nКакое значение у A | B при A=1?",
            tables: true);

        Assert.That(lines[0].Table!.Rows, Has.Count.EqualTo(1));
        Assert.That(QuizDocxPlainText.Flatten(lines[1]), Is.EqualTo(string.Empty));
        Assert.That(QuizDocxPlainText.Flatten(lines[2]), Is.EqualTo("Какое значение у A | B при A=1?"));
    }

    private static string[] FlattenLines(IReadOnlyList<QuizDocxLine> lines) =>
        lines.Select(QuizDocxPlainText.Flatten).ToArray();

    private static string CellText(QuizDocxTableCell cell) =>
        QuizDocxPlainText.Flatten(cell.Segments);
}
