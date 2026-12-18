using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public static partial class QuizDocxWriter
{
    private static Table CreatePromptTable(QuizDocxTable table)
    {
        var columnWidths = PromptTableColumnWidths(table);
        var tableWidth = columnWidths.Sum();
        var wordTable = new Table();
        var properties = new TableProperties();
        properties.AppendChild(new TableWidth
        {
            Width = tableWidth.ToString(CultureInfo.InvariantCulture),
            Type = TableWidthUnitValues.Dxa
        });
        properties.AppendChild(new TableLayout { Type = TableLayoutValues.Fixed });
        var borders = new TableBorders();
        borders.AppendChild(new TopBorder { Val = BorderValues.Single, Size = 4U, Color = CodeBlockBorderColor });
        borders.AppendChild(new LeftBorder { Val = BorderValues.Single, Size = 4U, Color = CodeBlockBorderColor });
        borders.AppendChild(new BottomBorder { Val = BorderValues.Single, Size = 4U, Color = CodeBlockBorderColor });
        borders.AppendChild(new RightBorder { Val = BorderValues.Single, Size = 4U, Color = CodeBlockBorderColor });
        borders.AppendChild(new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4U, Color = CodeBlockBorderColor });
        borders.AppendChild(new InsideVerticalBorder { Val = BorderValues.Single, Size = 4U, Color = CodeBlockBorderColor });
        properties.AppendChild(borders);
        wordTable.AppendChild(properties);

        var grid = new TableGrid();
        foreach (var width in columnWidths)
        {
            grid.AppendChild(new GridColumn { Width = width.ToString(CultureInfo.InvariantCulture) });
        }

        wordTable.AppendChild(grid);
        var hasRowHeaders = table.Headers.Count > 0 && !HasNonEmptySegmentText(table.Headers[0]);
        wordTable.AppendChild(CreatePromptTableRow(
            table.Headers,
            table.Alignments,
            columnWidths,
            isHeader: true));
        foreach (var row in table.Rows)
        {
            wordTable.AppendChild(CreatePromptTableRow(
                row,
                table.Alignments,
                columnWidths,
                isHeader: false,
                hasRowHeaders));
        }

        return wordTable;
    }

    private static bool HasNonEmptySegmentText(QuizDocxTableCell cell) =>
        cell.Segments.Any(segment => !string.IsNullOrWhiteSpace(segment.Text));

    private static int[] PromptTableColumnWidths(QuizDocxTable table)
    {
        var columnCount = Math.Max(1, table.Alignments.Count);
        var content = new int[columnCount];
        MeasurePromptRow(table.Headers, content);
        foreach (var row in table.Rows)
        {
            MeasurePromptRow(row, content);
        }

        var widths = new int[columnCount];
        var sum = 0;
        for (var index = 0; index < columnCount; index++)
        {
            widths[index] = Math.Max(PromptTableMinContentTwips, content[index])
                + PromptTableHorizontalMarginTwips;
            sum += widths[index];
        }

        if (sum <= CodeTableWidthTwips)
        {
            return widths;
        }

        var used = 0;
        for (var index = 0; index < columnCount - 1; index++)
        {
            widths[index] = Math.Max(1, (int)((long)widths[index] * CodeTableWidthTwips / sum));
            used += widths[index];
        }

        widths[columnCount - 1] = Math.Max(1, CodeTableWidthTwips - used);
        return widths;
    }

    private static void MeasurePromptRow(IReadOnlyList<QuizDocxTableCell> cells, int[] content)
    {
        var count = Math.Min(cells.Count, content.Length);
        for (var index = 0; index < count; index++)
        {
            content[index] = Math.Max(content[index], MeasurePromptCellContent(cells[index]));
        }
    }

    private static int MeasurePromptCellContent(QuizDocxTableCell cell)
    {
        var width = 0;
        foreach (var segment in cell.Segments)
        {
            if (segment.Text.Length == 0)
            {
                continue;
            }

            var perChar = segment.Kind == QuizDocxSegmentKind.InlineCode
                ? CourierCharTwips
                : CalibriCharTwips;
            width += segment.Text.Length * perChar;
        }

        return width;
    }

    private static TableRow CreatePromptTableRow(
        IReadOnlyList<QuizDocxTableCell> cells,
        IReadOnlyList<QuizDocxTableAlignment> alignments,
        int[] columnWidths,
        bool isHeader,
        bool hasRowHeaders = false)
    {
        var row = new TableRow();
        var rowProperties = new TableRowProperties();
        rowProperties.AppendChild(new CantSplit());
        if (isHeader)
        {
            rowProperties.AppendChild(new TableHeader());
        }

        row.AppendChild(rowProperties);
        for (var index = 0; index < alignments.Count; index++)
        {
            var cell = index < cells.Count
                ? cells[index]
                : new QuizDocxTableCell([]);
            var widthTwips = index < columnWidths.Length
                ? columnWidths[index].ToString(CultureInfo.InvariantCulture)
                : "1";
            var cellIsHeader = isHeader || (hasRowHeaders && index == 0);
            row.AppendChild(CreatePromptTableCell(cell, alignments[index], cellIsHeader, widthTwips));
        }

        return row;
    }

    private static TableCell CreatePromptTableCell(
        QuizDocxTableCell cell,
        QuizDocxTableAlignment alignment,
        bool isHeader,
        string widthTwips)
    {
        var wordCell = new TableCell();
        var properties = new TableCellProperties();
        properties.AppendChild(new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = widthTwips });
        properties.AppendChild(new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center });
        if (isHeader)
        {
            properties.AppendChild(new Shading
            {
                Val = ShadingPatternValues.Clear,
                Fill = CodeBlockFill,
                Color = "auto"
            });
        }

        var margins = new TableCellMargin();
        margins.AppendChild(new TopMargin { Width = "60", Type = TableWidthUnitValues.Dxa });
        margins.AppendChild(new BottomMargin { Width = "60", Type = TableWidthUnitValues.Dxa });
        margins.AppendChild(new LeftMargin { Width = "80", Type = TableWidthUnitValues.Dxa });
        margins.AppendChild(new RightMargin { Width = "80", Type = TableWidthUnitValues.Dxa });
        properties.AppendChild(margins);
        wordCell.AppendChild(properties);

        var paragraph = new Paragraph();
        var paragraphProperties = new ParagraphProperties();
        paragraphProperties.AppendChild(new SpacingBetweenLines { Before = TightSpacingTwips, After = TightSpacingTwips });
        paragraphProperties.AppendChild(new Justification { Val = ToJustification(alignment) });
        paragraph.AppendChild(paragraphProperties);

        if (cell.Segments.Count == 0)
        {
            paragraph.AppendChild(CreateRun(string.Empty, QuizDocxSegmentKind.Text, isHeader, fontSize: null));
        }
        else
        {
            foreach (var segment in cell.Segments)
            {
                paragraph.AppendChild(CreateRun(segment.Text, segment.Kind, isHeader, fontSize: null));
            }
        }

        wordCell.AppendChild(paragraph);
        return wordCell;
    }

    private static JustificationValues ToJustification(QuizDocxTableAlignment alignment) =>
        alignment switch
        {
            QuizDocxTableAlignment.Center => JustificationValues.Center,
            QuizDocxTableAlignment.Right => JustificationValues.Right,
            _ => JustificationValues.Left
        };

    private static Table CreateMatchingTable(
        IReadOnlyList<QuizDocxLine> terms,
        IReadOnlyList<QuizDocxLine> meanings)
    {
        var rowCount = Math.Max(terms.Count, meanings.Count);
        var table = new Table();
        var properties = new TableProperties();
        properties.AppendChild(new TableWidth
        {
            Width = FullTextColumnWidthPct,
            Type = TableWidthUnitValues.Pct
        });
        var borders = new TableBorders();
        borders.AppendChild(new TopBorder { Val = BorderValues.Nil });
        borders.AppendChild(new LeftBorder { Val = BorderValues.Nil });
        borders.AppendChild(new BottomBorder { Val = BorderValues.Nil });
        borders.AppendChild(new RightBorder { Val = BorderValues.Nil });
        borders.AppendChild(new InsideHorizontalBorder { Val = BorderValues.Nil });
        borders.AppendChild(new InsideVerticalBorder { Val = BorderValues.Nil });
        properties.AppendChild(borders);
        table.AppendChild(properties);

        for (var index = 0; index < rowCount; index++)
        {
            var left = index < terms.Count ? terms[index] : new QuizDocxLine([]);
            var right = index < meanings.Count ? meanings[index] : new QuizDocxLine([]);
            var row = new TableRow();
            row.AppendChild(CreateCell(left));
            row.AppendChild(CreateCell(right));
            table.AppendChild(row);
        }

        return table;
    }

    private static TableCell CreateCell(QuizDocxLine content)
    {
        var cell = new TableCell();
        var properties = new TableCellProperties();
        properties.AppendChild(new TableCellWidth { Type = TableWidthUnitValues.Pct, Width = "2500" });
        cell.AppendChild(properties);

        var paragraphs = SplitCellParagraphs(content).ToList();
        if (paragraphs.Count == 0)
        {
            cell.AppendChild(CreateParagraph([]));
            return cell;
        }

        foreach (var line in paragraphs)
        {
            cell.AppendChild(CreateParagraph(line.Segments, plainInlineCode: content.PlainInlineCode));
        }

        return cell;
    }

    private static IEnumerable<QuizDocxLine> SplitCellParagraphs(QuizDocxLine cell)
    {
        var current = new List<QuizDocxSegment>();
        foreach (var segment in cell.Segments)
        {
            if (segment.Kind == QuizDocxSegmentKind.Text && segment.Text == "\n")
            {
                yield return new QuizDocxLine(current);
                current = [];
                continue;
            }

            current.Add(segment);
        }

        yield return new QuizDocxLine(current);
    }

}
