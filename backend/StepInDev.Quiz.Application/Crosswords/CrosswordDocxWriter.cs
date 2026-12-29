using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public static class CrosswordDocxWriter
{
    private const string BodyFont = "Calibri";
    private const string BodyFontSize = "24";
    private const string TitleFontSize = "28";
    // Half-points: 20 = 10pt clue numbers in the top-left of each start cell.
    private const string ClueNumberFontSize = "20";
    private const string LetterFontSize = "20";
    private const string DocumentLanguage = "ru-RU";
    // Override Word/LibreOffice Normal “space after” so clue lines sit tightly.
    private const string TightSpacingTwips = "0";
    // ~0.85 cm square cells in twips (1 cm ≈ 567 twips).
    private const int CellSizeTwips = 482;
    // A4 portrait content width with typical margins (~15.87 cm).
    private const int MaxTableWidthTwips = 9000;

    public static byte[] Write(CrosswordGenerationResult result, string title)
    {
        ArgumentNullException.ThrowIfNull(result);
        return Write(result.Layout, title);
    }

    public static byte[] Write(CrosswordLayout layout, string title)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(title);

        using var stream = new MemoryStream();
        using (var word = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
        {
            var main = word.AddMainDocumentPart();
            var body = new Body();
            var wordDocument = new Document();
            wordDocument.AppendChild(body);
            main.Document = wordDocument;

            var displayTitle = string.IsNullOrWhiteSpace(title) ? "Кроссворд" : title.Trim();
            body.AppendChild(CreateTextParagraph(displayTitle, bold: true, fontSize: TitleFontSize));
            body.AppendChild(CreateEmptyParagraph());

            if (layout.Rows > 0 && layout.Columns > 0)
            {
                body.AppendChild(CreateGridTable(layout, fillLetters: false));
                body.AppendChild(CreateEmptyParagraph());
            }

            AppendClueSection(body, "По горизонтали", layout.Across);
            AppendClueSection(body, "По вертикали", layout.Down);

            body.AppendChild(CreatePageBreakParagraph());
            body.AppendChild(CreateTextParagraph("Ответы", bold: true, fontSize: TitleFontSize));
            body.AppendChild(CreateEmptyParagraph());

            if (layout.Rows > 0 && layout.Columns > 0)
            {
                body.AppendChild(CreateGridTable(layout, fillLetters: true));
                body.AppendChild(CreateEmptyParagraph());
            }

            main.Document.Save();
        }

        return stream.ToArray();
    }

    private static void AppendClueSection(
        Body body,
        string heading,
        IReadOnlyList<CrosswordPlacement> placements)
    {
        body.AppendChild(CreateTextParagraph(heading, bold: true, fontSize: BodyFontSize));
        if (placements.Count == 0)
        {
            body.AppendChild(CreateTextParagraph("—", bold: false, fontSize: BodyFontSize));
            body.AppendChild(CreateEmptyParagraph());
            return;
        }

        foreach (var placement in placements)
        {
            body.AppendChild(CreateTextParagraph(
                $"{placement.Number}. {placement.Clue}",
                bold: false,
                fontSize: BodyFontSize));
        }

        body.AppendChild(CreateEmptyParagraph());
    }

    private static Table CreateGridTable(CrosswordLayout layout, bool fillLetters)
    {
        var startNumbers = BuildStartNumbers(layout);
        var cellSizeTwips = Math.Min(CellSizeTwips, MaxTableWidthTwips / layout.Columns);
        var cellSizeTwipsText = cellSizeTwips.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var table = new Table();
        var properties = new TableProperties();
        properties.AppendChild(new TableWidth
        {
            Width = (layout.Columns * cellSizeTwips).ToString(System.Globalization.CultureInfo.InvariantCulture),
            Type = TableWidthUnitValues.Dxa
        });
        properties.AppendChild(new TableLayout { Type = TableLayoutValues.Fixed });
        var borders = new TableBorders();
        borders.AppendChild(new TopBorder { Val = BorderValues.Nil });
        borders.AppendChild(new LeftBorder { Val = BorderValues.Nil });
        borders.AppendChild(new BottomBorder { Val = BorderValues.Nil });
        borders.AppendChild(new RightBorder { Val = BorderValues.Nil });
        borders.AppendChild(new InsideHorizontalBorder { Val = BorderValues.Nil });
        borders.AppendChild(new InsideVerticalBorder { Val = BorderValues.Nil });
        properties.AppendChild(borders);
        table.AppendChild(properties);

        var grid = new TableGrid();
        for (var column = 0; column < layout.Columns; column++)
        {
            grid.AppendChild(new GridColumn { Width = cellSizeTwipsText });
        }

        table.AppendChild(grid);

        for (var row = 0; row < layout.Rows; row++)
        {
            var tableRow = new TableRow();
            var rowProperties = new TableRowProperties();
            rowProperties.AppendChild(new TableRowHeight
            {
                Val = (uint)cellSizeTwips,
                HeightType = HeightRuleValues.Exact
            });
            tableRow.AppendChild(rowProperties);

            for (var column = 0; column < layout.Columns; column++)
            {
                var letter = layout.GetCell(row, column);
                startNumbers.TryGetValue((row, column), out var number);
                tableRow.AppendChild(CreateCell(letter, number, fillLetters, cellSizeTwipsText));
            }

            table.AppendChild(tableRow);
        }

        return table;
    }

    private static Dictionary<(int Row, int Column), int> BuildStartNumbers(CrosswordLayout layout)
    {
        var numbers = new Dictionary<(int Row, int Column), int>();
        foreach (var placement in layout.Across.Concat(layout.Down))
        {
            numbers[(placement.Row, placement.Column)] = placement.Number;
        }

        return numbers;
    }

    private static TableCell CreateCell(char? letter, int number, bool fillLetters, string cellSizeTwipsText)
    {
        var cell = new TableCell();
        var properties = new TableCellProperties();
        properties.AppendChild(new TableCellWidth
        {
            Type = TableWidthUnitValues.Dxa,
            Width = cellSizeTwipsText
        });
        properties.AppendChild(new TableCellVerticalAlignment
        {
            Val = TableVerticalAlignmentValues.Top
        });
        // Keep clue numbers snug in the top-left corner.
        properties.AppendChild(new TableCellMargin
        {
            TopMargin = new TopMargin { Width = "20", Type = TableWidthUnitValues.Dxa },
            LeftMargin = new LeftMargin { Width = "20", Type = TableWidthUnitValues.Dxa },
            BottomMargin = new BottomMargin { Width = "0", Type = TableWidthUnitValues.Dxa },
            RightMargin = new RightMargin { Width = "0", Type = TableWidthUnitValues.Dxa }
        });

        if (letter is null)
        {
            var emptyBorders = new TableCellBorders();
            emptyBorders.AppendChild(new TopBorder { Val = BorderValues.Nil });
            emptyBorders.AppendChild(new LeftBorder { Val = BorderValues.Nil });
            emptyBorders.AppendChild(new BottomBorder { Val = BorderValues.Nil });
            emptyBorders.AppendChild(new RightBorder { Val = BorderValues.Nil });
            properties.AppendChild(emptyBorders);
            cell.AppendChild(properties);
            cell.AppendChild(CreateCellParagraph(new List<Run>(), JustificationValues.Left));
            return cell;
        }

        var letterBorders = new TableCellBorders();
        letterBorders.AppendChild(CreateSingleBorder<TopBorder>());
        letterBorders.AppendChild(CreateSingleBorder<LeftBorder>());
        letterBorders.AppendChild(CreateSingleBorder<BottomBorder>());
        letterBorders.AppendChild(CreateSingleBorder<RightBorder>());
        properties.AppendChild(letterBorders);
        cell.AppendChild(properties);

        if (fillLetters || CrosswordText.IsFixedSeparator(letter.Value))
        {
            // Reserve the number strip in every filled cell so characters share a baseline.
            var numberText = number > 0
                ? number.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : " ";
            cell.AppendChild(CreateCellParagraph(
                [CreateRun(numberText, ClueNumberFontSize, bold: number > 0)],
                JustificationValues.Left));
            cell.AppendChild(CreateCellParagraph(
                [CreateRun(letter.Value.ToString(), LetterFontSize, bold: true, includeSpellcheckLanguage: false)],
                JustificationValues.Center));
        }
        else if (number > 0)
        {
            cell.AppendChild(CreateCellParagraph(
                [
                    CreateRun(
                        number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ClueNumberFontSize,
                        bold: true)
                ],
                JustificationValues.Left));
        }
        else
        {
            cell.AppendChild(CreateCellParagraph(
                [CreateRun(" ", LetterFontSize, bold: false)],
                JustificationValues.Left));
        }

        return cell;
    }

    private static TBorder CreateSingleBorder<TBorder>()
        where TBorder : BorderType, new() =>
        new()
        {
            Val = BorderValues.Single,
            Size = 4U,
            Space = 0U,
            Color = "000000"
        };

    private static Paragraph CreatePageBreakParagraph()
    {
        var paragraph = new Paragraph();
        var run = new Run();
        run.AppendChild(new Break { Type = BreakValues.Page });
        paragraph.AppendChild(run);
        return paragraph;
    }

    private static Paragraph CreateEmptyParagraph() =>
        CreateTextParagraph(string.Empty, bold: false, fontSize: BodyFontSize);

    private static Paragraph CreateTextParagraph(string text, bool bold, string fontSize)
    {
        var paragraph = new Paragraph();
        var properties = new ParagraphProperties();
        properties.AppendChild(new SpacingBetweenLines
        {
            Before = TightSpacingTwips,
            After = TightSpacingTwips
        });
        paragraph.AppendChild(properties);
        paragraph.AppendChild(CreateRun(text, fontSize, bold));
        return paragraph;
    }

    private static Paragraph CreateCellParagraph(List<Run> runs, JustificationValues alignment)
    {
        var paragraph = new Paragraph();
        var properties = new ParagraphProperties();
        properties.AppendChild(new Justification { Val = alignment });
        properties.AppendChild(new SpacingBetweenLines
        {
            Before = "0",
            After = "0",
            Line = "200",
            LineRule = LineSpacingRuleValues.Exact
        });
        paragraph.AppendChild(properties);

        if (runs.Count == 0)
        {
            paragraph.AppendChild(CreateRun(string.Empty, BodyFontSize, bold: false));
            return paragraph;
        }

        foreach (var run in runs)
        {
            paragraph.AppendChild(run);
        }

        return paragraph;
    }

    private static Run CreateRun(string text, string fontSize, bool bold, bool includeSpellcheckLanguage = true)
    {
        var run = new Run();
        var runProperties = new RunProperties();
        runProperties.AppendChild(new RunFonts
        {
            Ascii = BodyFont,
            HighAnsi = BodyFont,
            ComplexScript = BodyFont,
            EastAsia = BodyFont
        });
        if (bold)
        {
            runProperties.AppendChild(new Bold());
        }

        if (!includeSpellcheckLanguage)
        {
            runProperties.AppendChild(new NoProof());
        }

        runProperties.AppendChild(new FontSize { Val = fontSize });
        runProperties.AppendChild(new FontSizeComplexScript { Val = fontSize });
        if (includeSpellcheckLanguage)
        {
            runProperties.AppendChild(new Languages
            {
                Val = DocumentLanguage,
                EastAsia = DocumentLanguage,
                Bidi = DocumentLanguage
            });
        }

        run.AppendChild(runProperties);
        var textElement = new Text(text);
        if (text.Length > 0 && (text[0] == ' ' || text[^1] == ' ' || text.Contains(' ', StringComparison.Ordinal)))
        {
            textElement.Space = SpaceProcessingModeValues.Preserve;
        }

        run.AppendChild(textElement);
        return run;
    }
}
