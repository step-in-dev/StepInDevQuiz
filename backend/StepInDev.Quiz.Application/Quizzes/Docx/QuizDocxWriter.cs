using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public static partial class QuizDocxWriter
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
                        foreach (var line in question.OptionLines)
                        {
                            var isCode = IsCodeBlockParagraph(line.Segments);
                            body.AppendChild(CreateParagraph(
                                line.Segments,
                                spaceAfterTwips: isCode ? null : OptionSpacingAfterTwips,
                                leftIndentTwips: isCode
                                    ? OptionCodeIndentTwips
                                    : OptionIndentTwips,
                                plainInlineCode: line.PlainInlineCode));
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
                AppendAnswer(body, answer);
            }

            main.Document.Save();
        }

        return stream.ToArray();
    }

    private static void AppendAnswer(Body body, QuizDocxAnswer answer)
    {
        var lines = SplitAnswerLines(answer.Segments);
        if (IsCodeBlockParagraph(lines[0]))
        {
            body.AppendChild(CreateParagraph([new QuizDocxSegment(QuizDocxSegmentKind.Text, $"{answer.Number}.")]));
            foreach (var line in lines)
            {
                body.AppendChild(CreateParagraph(
                    line,
                    leftIndentTwips: IsCodeBlockParagraph(line) ? null : OptionIndentTwips));
            }

            return;
        }

        var first = new List<QuizDocxSegment>(lines[0].Count + 1)
        {
            new(QuizDocxSegmentKind.Text, $"{answer.Number}. ")
        };
        first.AddRange(lines[0]);
        var paragraph = CreateParagraph(first);
        foreach (var line in lines.Skip(1))
        {
            var lineBreak = new Run();
            lineBreak.AppendChild(new Break());
            paragraph.AppendChild(lineBreak);
            foreach (var segment in line)
            {
                paragraph.AppendChild(CreateRun(segment.Text, segment.Kind, bold: false, fontSize: null));
            }
        }

        body.AppendChild(paragraph);
    }

    private static List<List<QuizDocxSegment>> SplitAnswerLines(IReadOnlyList<QuizDocxSegment> segments)
    {
        var lines = new List<List<QuizDocxSegment>> { new() };
        foreach (var segment in segments)
        {
            if (segment is { Kind: QuizDocxSegmentKind.Text, Text: "\n" })
            {
                lines.Add([]);
            }
            else
            {
                lines[^1].Add(segment);
            }
        }

        return lines;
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

            body.AppendChild(CreateParagraph(
                lines[index].Segments,
                plainInlineCode: lines[index].PlainInlineCode));
            index += 1;
        }
    }

    private static Paragraph CreateParagraph(
        IReadOnlyList<QuizDocxSegment> segments,
        bool bold = false,
        string? fontSize = null,
        string? spaceBeforeTwips = null,
        string? spaceAfterTwips = null,
        string? leftIndentTwips = null,
        bool plainInlineCode = false)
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
            paragraph.AppendChild(CreateRun(segment.Text, segment.Kind, bold, fontSize, plainInlineCode));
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
        string? fontSize,
        bool plainInlineCode = false)
    {
        var run = new Run();
        var runProperties = new RunProperties();

        switch (kind)
        {
            case QuizDocxSegmentKind.InlineCode when !plainInlineCode:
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

            case QuizDocxSegmentKind.InlineCode:
            case QuizDocxSegmentKind.CodeIndent:
                ApplyCodeFont(runProperties);
                ApplyFontSize(
                    runProperties,
                    plainInlineCode ? BodyFontSize : InlineCodeFontSize);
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
        if (text.Contains(' ', StringComparison.Ordinal) || text.Contains('\t', StringComparison.Ordinal))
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
