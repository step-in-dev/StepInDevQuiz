using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Tests.Views;

[TestFixture]
public sealed class TableGridPasteTests
{
    private static readonly string[] HeadersAB = ["A", "B"];
    private static readonly string[] Row12 = ["1", "2"];
    private static readonly string[] SparseRow = ["A", string.Empty, "C"];
    private static readonly string[] Tens = ["10", "20", "30"];
    private static readonly string[] ThreeDefaultHeaders = ["Столбец 1", "Столбец 2", "Столбец 3"];
    private static readonly string[] ShiftedAB = [string.Empty, "A", "B"];
    private static readonly string[] ShiftedXY = [string.Empty, "x", "y"];
    private static readonly string[] EmptyRow3 = [string.Empty, string.Empty, string.Empty];
    private static readonly string[] CornerYZ = [string.Empty, "Y", "Z"];
    private static readonly string[] HiddenNameY = ["Имя", "Y"];
    private static readonly string[] QuotedFirstRow = ["a b", "c"];
    private static readonly string[] QuotedSecondRow = ["say \"hi\"", "x y"];
    private static readonly string[] LiteralQuoteRow = ["\"a\" b", "c"];
    private static readonly string[] UnclosedQuoteRow = ["\"open", "1"];
    private static readonly string[] FlattenedCell = ["a b"];

    [TestCase(null)]
    [TestCase("")]
    [TestCase("привет")]
    [TestCase("привет\n")]
    [TestCase("привет\r\n")]
    public void TryParseTabularText_SingleCellText_ReturnsNull(string? text) =>
        Assert.That(TableGridPaste.TryParseTabularText(text), Is.Null);

    [Test]
    public void TryParseTabularText_RangeWithTrailingBreak_SplitsRowsAndCells()
    {
        var rows = TableGridPaste.TryParseTabularText("A\tB\r\n1\t2\r\n");

        Assert.That(rows, Has.Count.EqualTo(2));
        Assert.That(rows![0], Is.EqualTo(HeadersAB));
        Assert.That(rows[1], Is.EqualTo(Row12));
    }

    [Test]
    public void TryParseTabularText_KeepsEmptyMiddleCellsAndTrimsSpaces()
    {
        var rows = TableGridPaste.TryParseTabularText(" A \t\tC");

        Assert.That(rows!.Single(), Is.EqualTo(SparseRow));
    }

    [Test]
    public void TryParseTabularText_SingleColumn_IsOneCellPerLine()
    {
        var rows = TableGridPaste.TryParseTabularText("10\n20\n30");

        Assert.That(rows!.Select(static row => row.Single()), Is.EqualTo(Tens));
    }

    [Test]
    public void TryParseTabularText_ExcelQuotedCells_StayWholeWithBreaksAsSpaces()
    {
        var rows = TableGridPaste.TryParseTabularText("\"a\r\nb\"\tc\r\n\"say \"\"hi\"\"\"\t\"x\ty\"\r\n");

        Assert.That(rows, Has.Count.EqualTo(2));
        Assert.That(rows![0], Is.EqualTo(QuotedFirstRow));
        Assert.That(rows[1], Is.EqualTo(QuotedSecondRow));
    }

    [Test]
    public void TryParseTabularText_QuoteNotClosingTheCell_IsLiteralText()
    {
        var rows = TableGridPaste.TryParseTabularText("\"a\" b\tc\n\"open\t1");

        Assert.That(rows![0], Is.EqualTo(LiteralQuoteRow));
        Assert.That(rows[1], Is.EqualTo(UnclosedQuoteRow));
    }

    [Test]
    public void TryParseTabularText_SingleQuotedMultilineCell_IsOneFlattenedCell()
    {
        var rows = TableGridPaste.TryParseTabularText("\"a\r\nb\"\r\n");

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.That(rows![0], Is.EqualTo(FlattenedCell));
    }

    [Test]
    public void Apply_RangeAtHeader_FillsHeadersAndBody()
    {
        var result = Paste(PromptTableCodec.CreateDefault(), new TableCellPosition(0, 0), "A\tB\n1\t2");

        Assert.That(result.Table.Headers, Is.EqualTo(HeadersAB));
        Assert.That(result.Table.Rows[0], Is.EqualTo(Row12));
        Assert.That(result.Table.Rows, Has.Count.EqualTo(2), "Existing rows stay");
        Assert.That(result.FocusCell, Is.EqualTo(new TableCellPosition(1, 1)));
    }

    [Test]
    public void Apply_RangeAtBodyCell_GrowsColumnsAndRows()
    {
        var result = Paste(PromptTableCodec.CreateDefault(), new TableCellPosition(1, 1), "A\tB\n1\t2\nx\ty");

        Assert.That(result.Table.Headers, Is.EqualTo(ThreeDefaultHeaders));
        Assert.That(result.Table.Alignments, Has.Count.EqualTo(3));
        Assert.That(result.Table.Alignments[2], Is.EqualTo(QuizDocxTableAlignment.Left));
        Assert.That(result.Table.Rows, Has.Count.EqualTo(3));
        Assert.That(result.Table.Rows[0], Is.EqualTo(ShiftedAB));
        Assert.That(result.Table.Rows[2], Is.EqualTo(ShiftedXY));
        Assert.That(result.FocusCell, Is.EqualTo(new TableCellPosition(3, 2)));
        Assert.That(result.Truncated, Is.False);
    }

    [Test]
    public void Apply_SingleRow_WritesAcrossCurrentRow()
    {
        var result = Paste(PromptTableCodec.CreateDefault(), new TableCellPosition(2, 0), "10\t20\t30");

        Assert.That(result.Table.Rows, Has.Count.EqualTo(2));
        Assert.That(result.Table.Rows[1], Is.EqualTo(Tens));
        Assert.That(result.Table.Rows[0], Is.EqualTo(EmptyRow3));
    }

    [Test]
    public void Apply_SingleColumn_WritesDownCurrentColumn()
    {
        var result = Paste(PromptTableCodec.CreateDefault(), new TableCellPosition(1, 1), "10\n20\n30");

        Assert.That(result.Table.Headers, Has.Count.EqualTo(2));
        Assert.That(result.Table.Rows.Select(static row => row[1]), Is.EqualTo(Tens));
        Assert.That(result.FocusCell, Is.EqualTo(new TableCellPosition(3, 1)));
    }

    [Test]
    public void Apply_RangeBeyondLimits_TruncatesAtMaxColumnsAndRows()
    {
        var wide = string.Join('\t', Enumerable.Range(1, 12));
        var text = string.Join('\n', Enumerable.Repeat(wide, 20));

        var result = Paste(PromptTableCodec.CreateDefault(), new TableCellPosition(1, 0), text);

        Assert.That(result.Table.Headers, Has.Count.EqualTo(PromptTableCodec.MaxColumns));
        Assert.That(result.Table.Rows, Has.Count.EqualTo(PromptTableCodec.MaxBodyRows));
        Assert.That(result.Table.Rows.All(static row => row.Count == PromptTableCodec.MaxColumns), Is.True);
        Assert.That(result.Table.Rows[^1][^1], Is.EqualTo("8"));
        Assert.That(result.Truncated, Is.True);
        Assert.That(
            result.FocusCell,
            Is.EqualTo(new TableCellPosition(PromptTableCodec.MaxBodyRows, PromptTableCodec.MaxColumns - 1)));
    }

    [Test]
    public void Apply_RowHeaders_NeverWritesTheEmptyCorner()
    {
        var table = PromptTableCodec.CreateDefault(columns: 3, hasRowHeaders: true);

        var result = Paste(table, new TableCellPosition(0, 0), "X\tY\tZ");

        Assert.That(result.Table.Headers, Is.EqualTo(CornerYZ));
        Assert.That(result.Table.HasRowHeaders, Is.True);
    }

    [Test]
    public void Apply_ExplicitRowHeadersFlag_ProtectsHiddenFirstHeader()
    {
        var table = PromptTableCodec.CreateDefault() with { Headers = ["Имя", "Столбец 2"] };

        var result = Paste(table, new TableCellPosition(0, 0), "X\tY", hasRowHeaders: true);

        Assert.That(result.Table.Headers, Is.EqualTo(HiddenNameY));
    }

    private static TablePasteResult Paste(
        EditableMarkdownTable table,
        TableCellPosition start,
        string text,
        bool? hasRowHeaders = null) =>
        TableGridPaste.Apply(table, start, TableGridPaste.TryParseTabularText(text)!, hasRowHeaders);
}
