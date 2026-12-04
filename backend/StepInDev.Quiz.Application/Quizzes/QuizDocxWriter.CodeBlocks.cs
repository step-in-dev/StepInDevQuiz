using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public static partial class QuizDocxWriter
{
    private static Table CreateNumberedCodeTable(IReadOnlyList<QuizDocxLine> lines, int start, int end)
    {
        var table = new Table();
        var properties = new TableProperties();
        var numberWidth = NumberColumnWidthTwips(end - start).ToString(CultureInfo.InvariantCulture);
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
        borders.AppendChild(new InsideVerticalBorder
        {
            Val = BorderValues.Single,
            Size = 8,
            Color = CodeBlockBorderColor
        });
        properties.AppendChild(borders);
        properties.AppendChild(new Shading
        {
            Val = ShadingPatternValues.Clear,
            Fill = CodeBlockFill,
            Color = "auto"
        });
        table.AppendChild(properties);

        var grid = new TableGrid();
        grid.AppendChild(new GridColumn { Width = numberWidth });
        grid.AppendChild(new GridColumn { Width = CodeTableWidthTwips.ToString(CultureInfo.InvariantCulture) });
        table.AppendChild(grid);

        for (var index = start; index < end; index++)
        {
            var numbers = new List<QuizDocxSegment>();
            var code = new List<QuizDocxSegment>();
            foreach (var segment in lines[index].Segments)
            {
                if (segment.Kind == QuizDocxSegmentKind.CodeLineNumber)
                {
                    numbers.Add(segment with { Text = segment.Text.Trim() });
                }
                else
                {
                    code.Add(segment);
                }
            }

            var row = new TableRow();
            var rowProperties = new TableRowProperties();
            rowProperties.AppendChild(new CantSplit());
            row.AppendChild(rowProperties);
            // Number gutter stays content-sized (Dxa). The code column is 100% pct
            // so leftover width from the 100% table does not inflate the gutter.
            row.AppendChild(CreateCodeTableCell(
                numbers,
                TableWidthUnitValues.Dxa,
                numberWidth,
                rightAlign: true,
                noWrap: true));
            row.AppendChild(CreateCodeTableCell(
                code,
                TableWidthUnitValues.Pct,
                FullTextColumnWidthPct,
                rightAlign: false,
                noWrap: false));
            table.AppendChild(row);
        }

        return table;
    }

    private static TableCell CreateCodeTableCell(
        List<QuizDocxSegment> segments,
        TableWidthUnitValues widthType,
        string width,
        bool rightAlign,
        bool noWrap)
    {
        var cell = new TableCell();
        var properties = new TableCellProperties();
        properties.AppendChild(new TableCellWidth { Type = widthType, Width = width });
        if (noWrap)
        {
            properties.AppendChild(new NoWrap());
        }

        properties.AppendChild(new Shading
        {
            Val = ShadingPatternValues.Clear,
            Fill = CodeBlockFill,
            Color = "auto"
        });
        properties.AppendChild(new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center });
        var margins = new TableCellMargin();
        margins.AppendChild(new LeftMargin
        {
            Width = rightAlign
                ? NumberCellLeftMarginTwips.ToString(CultureInfo.InvariantCulture)
                : "120",
            Type = TableWidthUnitValues.Dxa
        });
        margins.AppendChild(new RightMargin
        {
            Width = rightAlign
                ? NumberCellRightMarginTwips.ToString(CultureInfo.InvariantCulture)
                : "80",
            Type = TableWidthUnitValues.Dxa
        });
        properties.AppendChild(margins);
        cell.AppendChild(properties);

        var paragraph = new Paragraph();
        var paragraphProperties = new ParagraphProperties();
        paragraphProperties.AppendChild(new SpacingBetweenLines { Before = "40", After = "40" });
        if (rightAlign)
        {
            paragraphProperties.AppendChild(new Justification { Val = JustificationValues.Right });
        }

        paragraph.AppendChild(paragraphProperties);
        if (segments.Count == 0)
        {
            paragraph.AppendChild(CreateRun(string.Empty, QuizDocxSegmentKind.CodeLine, bold: false, fontSize: null));
        }
        else
        {
            foreach (var segment in segments)
            {
                paragraph.AppendChild(CreateRun(segment.Text, segment.Kind, bold: false, fontSize: null));
            }
        }

        cell.AppendChild(paragraph);
        return cell;
    }

    private static Paragraph CreateNumberedParagraph(
        string numberPrefix,
        IReadOnlyList<QuizDocxSegment> segments)
    {
        var paragraph = new Paragraph();
        var properties = new ParagraphProperties();
        properties.AppendChild(new SpacingBetweenLines
        {
            Before = QuestionSpacingBeforeTwips,
            After = TightSpacingTwips
        });
        paragraph.AppendChild(properties);
        paragraph.AppendChild(CreateRun(numberPrefix, QuizDocxSegmentKind.Text, bold: true, fontSize: null));
        foreach (var segment in segments)
        {
            paragraph.AppendChild(CreateRun(segment.Text, segment.Kind, bold: false, fontSize: null));
        }

        return paragraph;
    }

}
