using System.Globalization;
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
}
