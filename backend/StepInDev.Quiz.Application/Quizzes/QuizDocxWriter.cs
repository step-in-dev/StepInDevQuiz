using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StepInDev.Quiz.Domain.Quizzes;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace StepInDev.Quiz.Application.Quizzes;

public static class QuizDocxWriter
{
    private const string BodyFont = "Calibri";
    private const string CodeFont = "Courier New";
    private const string BodyFontSize = "24";
    private const string InlineCodeFontSize = "22";
    private const string InlineCodeFill = "F4F5F7";
    private const string InlineCodeBorderColor = "E1E4E8";
    private const string CodeBlockFill = "F7F8FA";
    private const string CodeBlockBorderColor = "C8CCD0";
    private const string CodeLineNumberColor = "4F6663";
    private const string CodeBlockIndentTwips = "288";
    // 9 pt — under a blank 12 pt line (240 twips).
    private const string QuestionSpacingBeforeTwips = "180";
    // Override Word/LibreOffice Normal “space after” so choices sit on single lines.
    private const string TightSpacingTwips = "0";
    // One 12 pt em — enough to mark the choice list without crowding the prompt.
    private const string OptionIndentTwips = "240";
    // 4 pt between А. / Б. lines — less than half of a 12 pt line.
    private const string OptionSpacingAfterTwips = "80";
    private const int CodeBlockLeftBorderSpacePoints = 8;
    // Choice letters sit at 240 twips. The code bar is drawn `space` points
    // left of the text indent, so add that padding or the bar sits in the margin.
    private const string OptionCodeIndentTwips = "400";
    private const int CourierCharTwips = 144;
    // Calibri 12 pt average glyph (~0.5 em). Generous enough for Cyrillic headers.
    private const int CalibriCharTwips = 130;
    private const int PromptTableMinContentTwips = 240;
    private const int PromptTableHorizontalMarginTwips = 160;
    private const int NumberCellLeftMarginTwips = 40;
    private const int NumberCellRightMarginTwips = 80;
    // ~16 cm in twips. Markdown prompt tables size to content and cap here
    // so they stay within the same band as MaxImageWidthEmu.
    private const int CodeTableWidthTwips = (int)(MaxImageWidthEmu * 1440 / EmuPerInch);
    // 5000 fiftieths of a percent = 100% of the text column (matching tables).
    private const string FullTextColumnWidthPct = "5000";
    private const string DocumentLanguage = "ru-RU";
    // ~16 cm text width in EMUs (914400 EMUs per inch; 16 cm ≈ 6.3 in).
    private const long MaxImageWidthEmu = 5_760_000;
    private const long EmuPerInch = 914_400;
    private const int AssumedDpi = 96;
    private const string DrawingMlPictureNamespace =
        "http://schemas.openxmlformats.org/drawingml/2006/picture";

    public static byte[] Write(QuizDocxDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        using var stream = new MemoryStream();
        using (var word = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
        {
            var main = word.AddMainDocumentPart();
            var body = new Body();
            var wordDocument = new Document();
            wordDocument.AppendChild(body);
            main.Document = wordDocument;

            body.AppendChild(CreateParagraph(
                [new QuizDocxSegment(QuizDocxSegmentKind.Text, document.Title)],
                bold: true,
                fontSize: "28"));

            var showPoints = document.Questions.Any(
                question => question.Points != QuizLimits.DefaultQuestionPoints);
            var imageIndex = 0;
            foreach (var question in document.Questions)
            {
                AppendPrompt(body, question.Number, question.Points, showPoints, question.PromptLines);
                if (question.Image is not null)
                {
                    AppendImage(main, body, question.Image, imageIndex++);
                }

                switch (question.BodyKind)
                {
                    case QuizDocxBodyKind.Options:
                        foreach (var segments in question.OptionLines.Select(line => line.Segments))
                        {
                            var isCode = IsCodeBlockParagraph(segments);
                            body.AppendChild(CreateParagraph(
                                segments,
                                spaceAfterTwips: isCode ? null : OptionSpacingAfterTwips,
                                leftIndentTwips: isCode
                                    ? OptionCodeIndentTwips
                                    : OptionIndentTwips));
                        }

                        break;
                    case QuizDocxBodyKind.OpenBlank:
                        body.AppendChild(CreateParagraph([]));
                        break;
                    case QuizDocxBodyKind.MatchingColumns:
                        body.AppendChild(CreateMatchingTable(question.MatchingTerms, question.MatchingMeanings));
                        break;
                }
            }

            body.AppendChild(CreateParagraph(
                [new QuizDocxSegment(QuizDocxSegmentKind.Text, "Ответы")],
                bold: true,
                fontSize: "28",
                spaceBeforeTwips: QuestionSpacingBeforeTwips,
                spaceAfterTwips: TightSpacingTwips));

            foreach (var answer in document.Answers)
            {
                var segments = new List<QuizDocxSegment>(answer.Segments.Count + 1)
                {
                    new(QuizDocxSegmentKind.Text, $"{answer.Number}. ")
                };
                segments.AddRange(answer.Segments);
                body.AppendChild(CreateParagraph(segments));
            }

            main.Document.Save();
        }

        return stream.ToArray();
    }

    private static void AppendPrompt(
        Body body,
        int number,
        int points,
        bool showPoints,
        IReadOnlyList<QuizDocxLine> promptLines)
    {
        var numberPrefix = showPoints
            ? $"{number}. ({points} б.) "
            : $"{number}. ";
        if (promptLines.Count == 0)
        {
            body.AppendChild(CreateNumberedParagraph(numberPrefix.TrimEnd(), []));
            return;
        }

        // Keep the number prefix off a leading code block or table so those
        // blocks keep their own indent/shading instead of mixing with "1. ".
        if (IsCodeBlockParagraph(promptLines[0].Segments) || promptLines[0].Table is not null)
        {
            body.AppendChild(CreateNumberedParagraph(numberPrefix, []));
            AppendLines(body, promptLines, 0);
            return;
        }

        body.AppendChild(CreateNumberedParagraph(numberPrefix, promptLines[0].Segments));
        AppendLines(body, promptLines, 1);
    }

    private static void AppendLines(Body body, IReadOnlyList<QuizDocxLine> lines, int start)
    {
        var index = start;
        while (index < lines.Count)
        {
            if (lines[index].Table is { } table)
            {
                body.AppendChild(CreatePromptTable(table));
                index += 1;
                continue;
            }

            if (IsNumberedCodeLine(lines[index].Segments))
            {
                var from = index;
                while (index < lines.Count && IsNumberedCodeLine(lines[index].Segments))
                {
                    index += 1;
                }

                body.AppendChild(CreateNumberedCodeTable(lines, from, index));
                continue;
            }

            body.AppendChild(CreateParagraph(lines[index].Segments));
            index += 1;
        }
    }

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

    private static void AppendImage(
        MainDocumentPart main,
        Body body,
        QuizDocxImage image,
        int imageIndex)
    {
        ArgumentNullException.ThrowIfNull(main);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(image);

        var partType = image.ContentType switch
        {
            QuizImage.PngContentType => ImagePartType.Png,
            QuizImage.JpegContentType => ImagePartType.Jpeg,
            _ => throw new InvalidQuizException("Поддерживаются только изображения PNG и JPEG.")
        };

        var imagePart = main.AddImagePart(partType);
        using (var dataStream = new MemoryStream(image.Data))
        {
            imagePart.FeedData(dataStream);
        }

        var relationshipId = main.GetIdOfPart(imagePart);
        var (widthEmu, heightEmu) = ScaleToMaxWidth(image.Width, image.Height);

        var picture = new PIC.Picture();
        var nvPic = new PIC.NonVisualPictureProperties();
        nvPic.AppendChild(new PIC.NonVisualDrawingProperties
        {
            Id = (UInt32Value)0U,
            Name = $"image{imageIndex}"
        });
        nvPic.AppendChild(new PIC.NonVisualPictureDrawingProperties());
        picture.AppendChild(nvPic);

        var blipFill = new PIC.BlipFill();
        blipFill.AppendChild(new A.Blip
        {
            Embed = relationshipId,
            CompressionState = A.BlipCompressionValues.Print
        });
        var stretch = new A.Stretch();
        stretch.AppendChild(new A.FillRectangle());
        blipFill.AppendChild(stretch);
        picture.AppendChild(blipFill);

        var shapeProps = new PIC.ShapeProperties();
        var transform = new A.Transform2D();
        transform.AppendChild(new A.Offset { X = 0L, Y = 0L });
        transform.AppendChild(new A.Extents { Cx = widthEmu, Cy = heightEmu });
        shapeProps.AppendChild(transform);
        var geometry = new A.PresetGeometry { Preset = A.ShapeTypeValues.Rectangle };
        geometry.AppendChild(new A.AdjustValueList());
        shapeProps.AppendChild(geometry);
        picture.AppendChild(shapeProps);

#pragma warning disable S1075 // DrawingML schema URI required by the Open XML picture part.
        var graphicData = new A.GraphicData
        {
            Uri = DrawingMlPictureNamespace
        };
#pragma warning restore S1075
        graphicData.AppendChild(picture);
        var graphic = new A.Graphic();
        graphic.AppendChild(graphicData);

        var inline = new DW.Inline();
        inline.AppendChild(new DW.Extent { Cx = widthEmu, Cy = heightEmu });
        inline.AppendChild(new DW.EffectExtent
        {
            LeftEdge = 0L,
            TopEdge = 0L,
            RightEdge = 0L,
            BottomEdge = 0L
        });
        inline.AppendChild(new DW.DocProperties
        {
            Id = (UInt32Value)(uint)(imageIndex + 1),
            Name = $"Picture {imageIndex + 1}"
        });
        var nvGraphic = new DW.NonVisualGraphicFrameDrawingProperties();
        nvGraphic.AppendChild(new A.GraphicFrameLocks { NoChangeAspect = true });
        inline.AppendChild(nvGraphic);
        inline.AppendChild(graphic);

        var drawing = new Drawing();
        drawing.AppendChild(inline);
        var run = new Run();
        run.AppendChild(drawing);
        var paragraph = new Paragraph();
        paragraph.AppendChild(run);
        body.AppendChild(paragraph);
    }

    private static (long WidthEmu, long HeightEmu) ScaleToMaxWidth(int widthPx, int heightPx)
    {
        var widthEmu = widthPx * EmuPerInch / AssumedDpi;
        var heightEmu = heightPx * EmuPerInch / AssumedDpi;
        if (widthEmu > MaxImageWidthEmu && widthEmu > 0)
        {
            heightEmu = heightEmu * MaxImageWidthEmu / widthEmu;
            widthEmu = MaxImageWidthEmu;
        }

        return (widthEmu, heightEmu);
    }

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
            cell.AppendChild(CreateParagraph(line.Segments));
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

    private static Paragraph CreateParagraph(
        IReadOnlyList<QuizDocxSegment> segments,
        bool bold = false,
        string? fontSize = null,
        string? spaceBeforeTwips = null,
        string? spaceAfterTwips = null,
        string? leftIndentTwips = null)
    {
        var paragraph = new Paragraph();
        if (IsCodeBlockParagraph(segments))
        {
            paragraph.AppendChild(CreateCodeBlockParagraphProperties(leftIndentTwips));
        }
        else
        {
            var properties = new ParagraphProperties();
            properties.AppendChild(new SpacingBetweenLines
            {
                Before = spaceBeforeTwips ?? TightSpacingTwips,
                After = spaceAfterTwips ?? TightSpacingTwips
            });
            if (leftIndentTwips is not null)
            {
                properties.AppendChild(new Indentation { Left = leftIndentTwips });
            }

            paragraph.AppendChild(properties);
        }

        if (segments.Count == 0)
        {
            paragraph.AppendChild(CreateRun(string.Empty, QuizDocxSegmentKind.Text, bold, fontSize));
            return paragraph;
        }

        foreach (var segment in segments)
        {
            paragraph.AppendChild(CreateRun(segment.Text, segment.Kind, bold, fontSize));
        }

        return paragraph;
    }

    private static bool IsCodeBlockParagraph(IReadOnlyList<QuizDocxSegment> segments) =>
        segments.Count > 0
        && segments.All(segment =>
            segment.Kind is QuizDocxSegmentKind.CodeLine or QuizDocxSegmentKind.CodeLineNumber);

    private static bool IsNumberedCodeLine(IReadOnlyList<QuizDocxSegment> segments) =>
        IsCodeBlockParagraph(segments)
        && segments.Any(segment => segment.Kind == QuizDocxSegmentKind.CodeLineNumber);

    private static int NumberColumnWidthTwips(int lineCount)
    {
        var digits = Math.Max(1, lineCount).ToString(CultureInfo.InvariantCulture).Length;
        return digits * CourierCharTwips + NumberCellLeftMarginTwips + NumberCellRightMarginTwips;
    }

    private static ParagraphProperties CreateCodeBlockParagraphProperties(string? leftIndentTwips = null)
    {
        var properties = new ParagraphProperties();
        properties.AppendChild(new Indentation { Left = leftIndentTwips ?? CodeBlockIndentTwips });
        properties.AppendChild(new SpacingBetweenLines { Before = "40", After = "40" });

        var borders = new ParagraphBorders();
        borders.AppendChild(new LeftBorder
        {
            Val = BorderValues.Single,
            Size = 12,
            Space = (uint)CodeBlockLeftBorderSpacePoints,
            Color = CodeBlockBorderColor
        });
        properties.AppendChild(borders);
        properties.AppendChild(new Shading
        {
            Val = ShadingPatternValues.Clear,
            Fill = CodeBlockFill,
            Color = "auto"
        });
        return properties;
    }

    private static Run CreateRun(
        string text,
        QuizDocxSegmentKind kind,
        bool bold,
        string? fontSize)
    {
        var run = new Run();
        var runProperties = new RunProperties();

        switch (kind)
        {
            case QuizDocxSegmentKind.InlineCode:
                ApplyCodeFont(runProperties);
                ApplyFontSize(runProperties, InlineCodeFontSize);
                runProperties.AppendChild(new Shading
                {
                    Val = ShadingPatternValues.Clear,
                    Fill = InlineCodeFill,
                    Color = "auto"
                });
                runProperties.AppendChild(new Border
                {
                    Val = BorderValues.Single,
                    Size = 4U,
                    Space = 1U,
                    Color = InlineCodeBorderColor
                });
                runProperties.AppendChild(new NoProof());
                break;

            case QuizDocxSegmentKind.CodeLine:
                ApplyCodeFont(runProperties);
                ApplyFontSize(runProperties, fontSize ?? BodyFontSize);
                runProperties.AppendChild(new NoProof());
                break;

            case QuizDocxSegmentKind.CodeLineNumber:
                ApplyCodeFont(runProperties);
                ApplyFontSize(runProperties, fontSize ?? BodyFontSize);
                runProperties.AppendChild(new Color { Val = CodeLineNumberColor });
                runProperties.AppendChild(new NoProof());
                break;

            default:
                ApplyBodyFont(runProperties);
                ApplyFontSize(runProperties, fontSize ?? BodyFontSize);
                runProperties.AppendChild(new Languages
                {
                    Val = DocumentLanguage,
                    EastAsia = DocumentLanguage,
                    Bidi = DocumentLanguage
                });
                break;
        }

        if (bold)
        {
            runProperties.AppendChild(new Bold());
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

    private static void ApplyBodyFont(RunProperties runProperties)
    {
        runProperties.AppendChild(new RunFonts
        {
            Ascii = BodyFont,
            HighAnsi = BodyFont,
            ComplexScript = BodyFont,
            EastAsia = BodyFont
        });
    }

    private static void ApplyCodeFont(RunProperties runProperties)
    {
        runProperties.AppendChild(new RunFonts
        {
            Ascii = CodeFont,
            HighAnsi = CodeFont,
            ComplexScript = CodeFont,
            EastAsia = CodeFont
        });
    }

    private static void ApplyFontSize(RunProperties runProperties, string fontSize)
    {
        runProperties.AppendChild(new FontSize { Val = fontSize });
        runProperties.AppendChild(new FontSizeComplexScript { Val = fontSize });
    }
}
