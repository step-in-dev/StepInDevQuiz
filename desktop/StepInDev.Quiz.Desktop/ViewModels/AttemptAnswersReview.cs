using System.Globalization;
using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record AttemptAnswerReviewItem(
    int Number,
    string Prompt,
    string Verdict,
    string AnswerText,
    bool IsPartial = false,
    Guid QuestionId = default,
    QuestionType QuestionType = QuestionType.SingleChoice,
    string ExpectedAnswerText = "",
    string RawSubmittedText = "",
    int EarnedPoints = 0,
    int TotalPoints = 1,
    bool IsManualOverride = false,
    OpenTextMode OpenTextMode = OpenTextMode.Text,
    string? ImageId = null)
{
    public string NumberedPrompt =>
        string.Create(CultureInfo.CurrentCulture, $"{Number}. {Prompt}");

    public string HeaderText =>
        string.IsNullOrEmpty(Verdict)
            ? NumberedPrompt
            : string.Create(CultureInfo.CurrentCulture, $"{NumberedPrompt} — {Verdict}");

    public bool HasVerdict => Verdict.Length > 0;

    public bool IsCorrect => Verdict is "верно" or "зачтено вручную";

    public bool IsIncorrect => Verdict is "неверно" or "неверно · вручную";

    public bool ShowExpected => !IsCorrect && ExpectedAnswerText.Length > 0;
}

internal static class AttemptAnswersReview
{
    public static IReadOnlyList<AttemptAnswerReviewItem> Build(QuizAttemptDetail detail) =>
        TryParse(detail, out var items, out _, out _) ? items : [];

    public static bool TryParse(
        QuizAttemptDetail detail,
        out IReadOnlyList<AttemptAnswerReviewItem> items,
        out int correct,
        out int total)
    {
        ArgumentNullException.ThrowIfNull(detail);
        items = [];
        correct = 0;
        total = 0;
        if (string.IsNullOrWhiteSpace(detail.AnswersJson)
            || string.IsNullOrWhiteSpace(detail.QuizSnapshotJson)
            || string.IsNullOrWhiteSpace(detail.GradeJson))
        {
            return false;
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
                return false;
            }

            var answersByQuestion = LastWins(submission.Answers, answer => answer.QuestionId);
            var gradesByQuestion = LastWins(grade.Questions, item => item.QuestionId);
            var built = new List<AttemptAnswerReviewItem>(snapshot.Questions.Count);
            var number = 1;
            foreach (var question in snapshot.Questions)
            {
                answersByQuestion.TryGetValue(question.Id, out var answer);
                gradesByQuestion.TryGetValue(question.Id, out var questionGrade);
                var answerText = FormatAnswer(question, answer);
                var (verdict, isPartial) = FormatVerdict(
                    question,
                    questionGrade,
                    SubmittedAnswerRules.HasReceivedAnswer(question, answer));
                var prompt = question.Prompt.Trim();
                var earned = questionGrade?.EarnedPoints ?? (questionGrade?.IsCorrect == true ? question.Points : 0);
                var totalPoints = questionGrade?.TotalPoints is int stored && stored > 0
                    ? stored
                    : question.Points;
                var imageId = detail.QuestionImageIds?.TryGetValue(question.Id, out var rawImageId) == true
                    && !string.IsNullOrWhiteSpace(rawImageId)
                    ? rawImageId
                    : null;
                built.Add(new AttemptAnswerReviewItem(
                    number,
                    prompt,
                    verdict,
                    answerText,
                    isPartial,
                    question.Id,
                    question.Type,
                    OpenTextKeyFormatter.Format(question.AcceptedAnswer, question.OpenTextRule),
                    question.Type == QuestionType.OpenText ? answer?.Text ?? string.Empty : string.Empty,
                    earned,
                    totalPoints,
                    questionGrade?.IsManualOverride == true,
                    question.OpenTextRule?.Mode ?? OpenTextMode.Text,
                    imageId));
                number++;
            }

            if (built.Count == 0)
            {
                return false;
            }

            items = built;
            correct = grade.Correct;
            total = grade.Total;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static (string Verdict, bool IsPartial) FormatVerdict(
        QuizSnapshotQuestion question,
        QuestionGrade? questionGrade,
        bool hasAnswer)
    {
        var totalPoints = questionGrade?.TotalPoints is int stored && stored > 0
            ? stored
            : question.Points;
        var earned = questionGrade?.EarnedPoints ?? 0;
        if (questionGrade?.IsManualOverride == true)
        {
            if (earned == totalPoints)
            {
                return ("зачтено вручную", false);
            }

            if (earned > 0)
            {
                return (
                    string.Create(CultureInfo.CurrentCulture, $"частично · вручную ({earned} из {totalPoints})"),
                    true);
            }

            return ("неверно · вручную", false);
        }

        if (questionGrade?.IsCorrect == true)
        {
            return ("верно", false);
        }

        if (earned > 0 && earned < totalPoints)
        {
            return (
                string.Create(CultureInfo.CurrentCulture, $"частично ({earned} из {totalPoints})"),
                true);
        }

        return (hasAnswer ? "неверно" : string.Empty, false);
    }

    internal static string FormatAnswer(QuizSnapshotQuestion question, SubmittedAnswer? answer)
    {
        if (answer is null)
        {
            return "—";
        }

        if (question.Type == QuestionType.OpenText)
        {
            if (string.IsNullOrWhiteSpace(answer.Text))
            {
                return "—";
            }

            return question.OpenTextRule?.Mode == OpenTextMode.ProgramOutput
                ? answer.Text.TrimEnd()
                : answer.Text.Trim();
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
        if (submittedIds.Count != question.Choices.Count)
        {
            return FormatUnalignedMatchingMeanings(submittedIds, byId);
        }

        var parts = new List<string>(question.Choices.Count);
        for (var i = 0; i < question.Choices.Count; i++)
        {
            var term = question.Choices[i].Text;
            var submittedId = submittedIds[i];
            if (submittedId == Guid.Empty)
            {
                parts.Add($"{term} → —");
                continue;
            }

            if (byId.TryGetValue(submittedId, out var meaning)
                && !string.IsNullOrWhiteSpace(meaning.Match))
            {
                parts.Add($"{term} → {meaning.Match}");
            }
            else
            {
                parts.Add($"{term} → {submittedId}");
            }
        }

        return parts.Count == 0
            ? "—"
            : string.Join(Environment.NewLine, parts);
    }

    private static Dictionary<Guid, T> LastWins<T>(IEnumerable<T> items, Func<T, Guid> key)
    {
        var map = new Dictionary<Guid, T>();
        foreach (var item in items)
        {
            map[key(item)] = item;
        }

        return map;
    }

    private static string FormatUnalignedMatchingMeanings(
        IReadOnlyList<Guid> submittedIds,
        Dictionary<Guid, QuizSnapshotChoice> byId)
    {
        var parts = new List<string>();
        foreach (var submittedId in submittedIds)
        {
            if (submittedId == Guid.Empty)
            {
                continue;
            }

            if (byId.TryGetValue(submittedId, out var meaning)
                && !string.IsNullOrWhiteSpace(meaning.Match))
            {
                parts.Add(meaning.Match);
            }
            else
            {
                parts.Add(submittedId.ToString());
            }
        }

        return parts.Count == 0
            ? "—"
            : string.Join(Environment.NewLine, parts);
    }
}
