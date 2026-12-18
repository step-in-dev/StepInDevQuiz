using System.Globalization;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Support;

internal static class QuizDocxTestHelpers
{
    public static readonly DateTimeOffset Now = new(2026, 10, 14, 12, 0, 0, TimeSpan.Zero);

    public static QuizAggregate CreateQuiz(string title, params Question[] questions)
    {
        var time = new StubTimeProvider(Now);
        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(title, questions, Now);
        return quiz;
    }

    public static string[] FlattenLines(IReadOnlyList<QuizDocxLine> lines) =>
        lines.Select(QuizDocxPlainText.Flatten).ToArray();

    public static string CellText(TableRow row, int cellIndex) =>
        row.Elements<TableCell>().ElementAt(cellIndex).InnerText;

    public static JustificationValues? CellJustification(TableRow row, int cellIndex) =>
        row.Elements<TableCell>().ElementAt(cellIndex)
            .GetFirstChild<Paragraph>()
            ?.ParagraphProperties
            ?.Justification
            ?.Val
            ?.Value;

    public static int CellWidthTwips(TableRow row, int cellIndex) =>
        int.Parse(
            row.Elements<TableCell>().ElementAt(cellIndex).TableCellProperties?.TableCellWidth?.Width?.Value
            ?? "0",
            CultureInfo.InvariantCulture);

    public static WordprocessingDocument OpenWritten(QuizDocxDocument document)
    {
        var bytes = QuizDocxWriter.Write(document);
        return WordprocessingDocument.Open(new MemoryStream(bytes), false);
    }

    public static QuizDocxLine LineWithCode(IReadOnlyList<QuizDocxLine> lines, string code) =>
        lines.Single(line => line.Segments.Any(
            segment => segment.Kind == QuizDocxSegmentKind.InlineCode && segment.Text == code));

    public static Run RunWithText(WordprocessingDocument word, string text) =>
        word.MainDocumentPart!.Document!.Body!.Descendants<Run>()
            .Single(run => run.InnerText == text);

    public static void AssertPlainInlineCode(Run run)
    {
        var properties = run.RunProperties!;
        Assert.That(properties.GetFirstChild<RunFonts>()?.Ascii?.Value, Is.EqualTo("Courier New"));
        Assert.That(properties.GetFirstChild<FontSize>()?.Val?.Value, Is.EqualTo("24"));
        Assert.That(properties.GetFirstChild<NoProof>(), Is.Not.Null);
        Assert.That(properties.GetFirstChild<Shading>(), Is.Null);
        Assert.That(properties.GetFirstChild<Border>(), Is.Null);
    }

    public static void AssertShadedInlineCode(Run run)
    {
        var properties = run.RunProperties!;
        Assert.That(properties.GetFirstChild<RunFonts>()?.Ascii?.Value, Is.EqualTo("Courier New"));
        Assert.That(properties.GetFirstChild<FontSize>()?.Val?.Value, Is.EqualTo("22"));
        Assert.That(properties.GetFirstChild<Shading>()?.Fill?.Value, Is.EqualTo("F4F5F7"));
        Assert.That(properties.GetFirstChild<Border>()?.Color?.Value, Is.EqualTo("E1E4E8"));
    }
}
