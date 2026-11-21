using System.Globalization;
using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record AttemptAnswerReviewItem(
    int Number,
    string Prompt,
    string Verdict,
    string AnswerText)
{
    public string NumberedPrompt =>
        string.Create(CultureInfo.CurrentCulture, $"{Number}. {Prompt}");

    public string HeaderText =>
        string.Create(CultureInfo.CurrentCulture, $"{NumberedPrompt} — {Verdict}");
}

internal static class AttemptAnswersReview
{
    public static IReadOnlyList<AttemptAnswerReviewItem> Build(QuizAttemptDetail detail)
    {
        ArgumentNullException.ThrowIfNull(detail);
        if (string.IsNullOrWhiteSpace(detail.AnswersJson)
            || string.IsNullOrWhiteSpace(detail.QuizSnapshotJson)
            || string.IsNullOrWhiteSpace(detail.GradeJson))
        {
            return [];
        }

        try
        {
            var snapshot = JsonSerializer.Deserialize(
                    detail.QuizSnapshotJson,
                    QuizSnapshotJsonContext.Default.QuizSnapshot)
                ?.WithNormalizedQuestionPoints();
            var submission = JsonSerializer.Deserialize(
                detail.AnswersJson,
                QuizSnapshotJsonContext.Default.QuizSubmission);
            var grade = JsonSerializer.Deserialize(
                detail.GradeJson,
                QuizSnapshotJsonContext.Default.QuizGrade);
            if (snapshot is null || submission is null || grade is null)
            {
                return [];
            }

            var answersByQuestion = submission.Answers.ToDictionary(answer => answer.QuestionId);
            var gradesByQuestion = grade.Questions.ToDictionary(item => item.QuestionId);
            var items = new List<AttemptAnswerReviewItem>(snapshot.Questions.Count);
            var number = 1;
            foreach (var question in snapshot.Questions)
            {
                answersByQuestion.TryGetValue(question.Id, out var answer);
                gradesByQuestion.TryGetValue(question.Id, out var questionGrade);
                var verdict = questionGrade?.IsCorrect == true ? "верно" : "неверно";
                var prompt = question.Prompt.Replace('\n', ' ').Trim();
                items.Add(new AttemptAnswerReviewItem(
                    number,
                    prompt,
                    verdict,
                    FormatAnswer(question, answer)));
                number++;
            }

            return items;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static string FormatAnswer(QuizSnapshotQuestion question, SubmittedAnswer? answer)
    {
        if (answer is null)
        {
            return "—";
        }

        if (question.Type == QuestionType.OpenText)
        {
            return string.IsNullOrWhiteSpace(answer.Text) ? "—" : answer.Text.Trim();
        }

        if (answer.ChoiceIds is null || answer.ChoiceIds.Count == 0)
        {
            return "—";
        }

        if (question.Type == QuestionType.Matching)
        {
            return FormatMatchingAnswer(question, answer.ChoiceIds);
        }

        var byId = question.Choices.ToDictionary(choice => choice.Id);
        var parts = new List<string>();
        foreach (var choiceId in answer.ChoiceIds)
        {
            if (byId.TryGetValue(choiceId, out var choice))
            {
                parts.Add(choice.Text);
            }
            else
            {
                parts.Add(choiceId.ToString());
            }
        }

        return parts.Count == 0
            ? "—"
            : string.Join(Environment.NewLine, parts);
    }

    private static string FormatMatchingAnswer(
        QuizSnapshotQuestion question,
        IReadOnlyList<Guid> submittedIds)
    {
        var byId = question.Choices.ToDictionary(choice => choice.Id);
        var parts = new List<string>(question.Choices.Count);
        var count = Math.Min(question.Choices.Count, submittedIds.Count);
        for (var i = 0; i < count; i++)
        {
            var term = question.Choices[i].Text;
            if (byId.TryGetValue(submittedIds[i], out var meaning)
                && !string.IsNullOrWhiteSpace(meaning.Match))
            {
                parts.Add($"{term} → {meaning.Match}");
            }
            else
            {
                parts.Add($"{term} → {submittedIds[i]}");
            }
        }

        return parts.Count == 0
            ? "—"
            : string.Join(Environment.NewLine, parts);
    }
}
