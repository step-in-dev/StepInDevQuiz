using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace StepInDev.Quiz.Application.Quizzes;

public static class QuizDocxWriter
{
    private const string CodeFont = "Courier New";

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
            body.AppendChild(CreateParagraph([]));

            foreach (var question in document.Questions)
            {
                AppendPrompt(body, question.Number, question.PromptLines);

                switch (question.BodyKind)
                {
                    case QuizDocxBodyKind.Options:
                        foreach (var line in question.OptionLines)
                        {
                            body.AppendChild(CreateParagraph(line.Segments));
                        }

                        break;
                    case QuizDocxBodyKind.OpenBlank:
                        body.AppendChild(CreateParagraph([]));
                        break;
                    case QuizDocxBodyKind.MatchingColumns:
                        body.AppendChild(CreateMatchingTable(question.MatchingTerms, question.MatchingMeanings));
                        break;
                }

                body.AppendChild(CreateParagraph([]));
            }

            body.AppendChild(CreateParagraph(
                [new QuizDocxSegment(QuizDocxSegmentKind.Text, "Ответы")],
                bold: true,
                fontSize: "28"));
            body.AppendChild(CreateParagraph([]));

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

    private static void AppendPrompt(Body body, int number, IReadOnlyList<QuizDocxLine> promptLines)
    {
        if (promptLines.Count == 0)
        {
            body.AppendChild(CreateParagraph(
                [new QuizDocxSegment(QuizDocxSegmentKind.Text, $"{number}.")]));
            return;
        }

        var first = new List<QuizDocxSegment>(promptLines[0].Segments.Count + 1)
        {
            new(QuizDocxSegmentKind.Text, $"{number}. ")
        };
        first.AddRange(promptLines[0].Segments);
        body.AppendChild(CreateParagraph(first));

        for (var index = 1; index < promptLines.Count; index++)
        {
            body.AppendChild(CreateParagraph(promptLines[index].Segments));
        }
    }

    private static Table CreateMatchingTable(
        IReadOnlyList<QuizDocxLine> terms,
        IReadOnlyList<QuizDocxLine> meanings)
    {
        var rowCount = Math.Max(terms.Count, meanings.Count);
        var table = new Table();
        var properties = new TableProperties();
        properties.AppendChild(new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct });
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
        string? fontSize = null)
    {
        var paragraph = new Paragraph();
        if (segments.Count == 0)
        {
            paragraph.AppendChild(CreateRun(string.Empty, monospace: false, bold, fontSize));
            return paragraph;
        }

        foreach (var segment in segments)
        {
            var monospace = segment.Kind is QuizDocxSegmentKind.InlineCode or QuizDocxSegmentKind.CodeLine;
            paragraph.AppendChild(CreateRun(segment.Text, monospace, bold, fontSize));
        }

        return paragraph;
    }

    private static Run CreateRun(string text, bool monospace, bool bold, string? fontSize)
    {
        var run = new Run();
        if (bold || fontSize is not null || monospace)
        {
            var runProperties = new RunProperties();
            if (bold)
            {
                runProperties.AppendChild(new Bold());
            }

            if (fontSize is not null)
            {
                runProperties.AppendChild(new FontSize { Val = fontSize });
                runProperties.AppendChild(new FontSizeComplexScript { Val = fontSize });
            }

            if (monospace)
            {
                runProperties.AppendChild(new RunFonts
                {
                    Ascii = CodeFont,
                    HighAnsi = CodeFont,
                    ComplexScript = CodeFont
                });
            }

            run.AppendChild(runProperties);
        }

        var textElement = new Text(text);
        if (text.Length > 0 && (text[0] == ' ' || text[^1] == ' ' || text.Contains(' ', StringComparison.Ordinal)))
        {
            textElement.Space = SpaceProcessingModeValues.Preserve;
        }

        run.AppendChild(textElement);
        return run;
    }
}
