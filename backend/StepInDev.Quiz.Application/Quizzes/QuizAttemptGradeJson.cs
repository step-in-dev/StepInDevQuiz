using System.Text.Json;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

internal static class QuizAttemptGradeJson
{
    public static (QuizSubmission Submission, QuizGrade Grade, QuizSnapshot Snapshot) Parse(QuizAttempt attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        if (string.IsNullOrWhiteSpace(attempt.AnswersJson)
            || string.IsNullOrWhiteSpace(attempt.GradeJson)
            || string.IsNullOrWhiteSpace(attempt.QuizSnapshotJson))
        {
            throw new QuizAttemptInvalidException("У попытки нет сохранённых ответов.");
        }

        var submission = JsonSerializer.Deserialize(
                attempt.AnswersJson,
                QuizSnapshotJsonContext.Default.QuizSubmission)
            ?? throw new QuizAttemptInvalidException("Не удалось прочитать ответы попытки.");
        var grade = JsonSerializer.Deserialize(
                attempt.GradeJson,
                QuizSnapshotJsonContext.Default.QuizGrade)
            ?? throw new QuizAttemptInvalidException("Не удалось прочитать оценку попытки.");
        var snapshot = JsonSerializer.Deserialize(
                attempt.QuizSnapshotJson,
                QuizSnapshotJsonContext.Default.QuizSnapshot)
            ?.WithNormalizedQuestionPoints()
            ?? throw new QuizAttemptInvalidException("Не удалось прочитать снимок теста.");
        return (submission, grade, snapshot);
    }

    public static string Serialize(QuizGrade grade) =>
        JsonSerializer.Serialize(grade, QuizSnapshotJsonContext.Default.QuizGrade);

    public static string? SubmittedText(QuizSubmission submission, Guid questionId)
    {
        foreach (var answer in submission.Answers)
        {
            if (answer.QuestionId == questionId)
            {
                return answer.Text;
            }
        }

        return null;
    }

    public static int CountOtherMatchingWrong(
        IReadOnlyList<QuizAttemptSnapshotRow> rows,
        Guid exceptAttemptId,
        Guid questionId,
        string? rawText,
        OpenTextRule? rule)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return 0;
        }

        var key = OpenTextMatcher.NormalizeForGrouping(rawText, rule);
        var count = 0;
        foreach (var row in rows)
        {
            if (row.Id == exceptAttemptId
                || string.IsNullOrWhiteSpace(row.AnswersJson)
                || string.IsNullOrWhiteSpace(row.GradeJson))
            {
                continue;
            }

            QuizSubmission? submission;
            QuizGrade? grade;
            try
            {
                submission = JsonSerializer.Deserialize(
                    row.AnswersJson,
                    QuizSnapshotJsonContext.Default.QuizSubmission);
                grade = JsonSerializer.Deserialize(
                    row.GradeJson,
                    QuizSnapshotJsonContext.Default.QuizGrade);
            }
            catch (JsonException)
            {
                continue;
            }

            if (submission is null || grade is null)
            {
                continue;
            }

            var text = SubmittedText(submission, questionId);
            if (string.IsNullOrWhiteSpace(text)
                || !string.Equals(
                    OpenTextMatcher.NormalizeForGrouping(text, rule),
                    key,
                    GroupingComparison(rule)))
            {
                continue;
            }

            var questionGrade = grade.Questions.FirstOrDefault(item => item.QuestionId == questionId);
            var totalPoints = questionGrade?.TotalPoints ?? 0;
            var earned = questionGrade?.EarnedPoints ?? 0;
            if (questionGrade is not { IsCorrect: true } || earned < totalPoints)
            {
                count++;
            }
        }

        return count;
    }

    private static StringComparison GroupingComparison(OpenTextRule? rule)
    {
        var mode = rule?.Mode ?? OpenTextMode.Text;
        if (mode == OpenTextMode.ProgramOutput || (mode == OpenTextMode.Text && rule?.CaseSensitive == true))
        {
            return StringComparison.Ordinal;
        }

        return StringComparison.OrdinalIgnoreCase;
    }
}
