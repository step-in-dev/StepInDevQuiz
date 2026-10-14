using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace StepInDev.Quiz.Application.Quizzes;

public static class QuizDocxWriter
{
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

            body.AppendChild(CreateParagraph(document.Title, bold: true, fontSize: "28"));
            body.AppendChild(CreateParagraph(string.Empty));

            foreach (var question in document.Questions)
            {
                AppendPrompt(body, question.Number, question.PromptLines);

                switch (question.BodyKind)
                {
                    case QuizDocxBodyKind.Options:
                        foreach (var line in question.OptionLines)
                        {
                            body.AppendChild(CreateParagraph(line));
                        }

                        break;
                    case QuizDocxBodyKind.OpenBlank:
                        body.AppendChild(CreateParagraph(string.Empty));
                        break;
                    case QuizDocxBodyKind.MatchingColumns:
                        body.AppendChild(CreateMatchingTable(question.MatchingTerms, question.MatchingMeanings));
                        break;
                }

                body.AppendChild(CreateParagraph(string.Empty));
            }

            body.AppendChild(CreateParagraph("Ответы", bold: true, fontSize: "28"));
            body.AppendChild(CreateParagraph(string.Empty));

            foreach (var answer in document.Answers)
            {
                body.AppendChild(CreateParagraph($"{answer.Number}. {answer.Text}"));
            }

            main.Document.Save();
        }

        return stream.ToArray();
    }

    private static void AppendPrompt(Body body, int number, IReadOnlyList<string> promptLines)
    {
        if (promptLines.Count == 0)
        {
            body.AppendChild(CreateParagraph($"{number}."));
            return;
        }

        body.AppendChild(CreateParagraph($"{number}. {promptLines[0]}"));
        for (var index = 1; index < promptLines.Count; index++)
        {
            body.AppendChild(CreateParagraph(promptLines[index]));
        }
    }

    private static Table CreateMatchingTable(IReadOnlyList<string> terms, IReadOnlyList<string> meanings)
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
            var left = index < terms.Count ? terms[index] : string.Empty;
            var right = index < meanings.Count ? meanings[index] : string.Empty;
            var row = new TableRow();
            row.AppendChild(CreateCell(left));
            row.AppendChild(CreateCell(right));
            table.AppendChild(row);
        }

        return table;
    }

    private static TableCell CreateCell(string text)
    {
        var cell = new TableCell();
        var properties = new TableCellProperties();
        properties.AppendChild(new TableCellWidth { Type = TableWidthUnitValues.Pct, Width = "2500" });
        cell.AppendChild(properties);
        foreach (var line in QuizDocxPlainText.ToLines(text))
        {
            cell.AppendChild(CreateParagraph(line));
        }

        return cell;
    }

    private static Paragraph CreateParagraph(string text, bool bold = false, string? fontSize = null)
    {
        var run = new Run();
        if (bold || fontSize is not null)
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

            run.AppendChild(runProperties);
        }

        run.AppendChild(new Text(text));
        var paragraph = new Paragraph();
        paragraph.AppendChild(run);
        return paragraph;
    }
}
