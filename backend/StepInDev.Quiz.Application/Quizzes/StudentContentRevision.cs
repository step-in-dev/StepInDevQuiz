using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

public static class StudentContentRevision
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static string Compute(QuizAggregate quiz)
    {
        ArgumentNullException.ThrowIfNull(quiz);

        var snapshot = quiz.Questions
            .OrderBy(question => question.Order)
            .Select(ToSnapshotQuestion)
            .ToList();

        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static SnapshotQuestion ToSnapshotQuestion(Question question)
    {
        var orderedChoices = question.Choices.OrderBy(choice => choice.Order).ToList();
        var terms = question.Type == QuestionType.Matching
            ? orderedChoices.Select(choice => choice.Text).ToList()
            : [];

        var choices = orderedChoices
            .Select(choice => new SnapshotChoice(
                choice.Id.ToString(),
                question.Type == QuestionType.Matching ? choice.Match : choice.Text))
            .ToList();

        return new SnapshotQuestion(
            question.Id.ToString(),
            ToStudentType(question.Type),
            question.Prompt,
            terms,
            choices);
    }

    private static string ToStudentType(QuestionType type)
    {
        return type switch
        {
            QuestionType.SingleChoice => QuizTakingService.SingleChoiceType,
            QuestionType.MultipleChoice => QuizTakingService.MultipleChoiceType,
            QuestionType.OpenText => QuizTakingService.OpenTextType,
            QuestionType.Order => QuizTakingService.OrderType,
            QuestionType.Matching => QuizTakingService.MatchingType,
            _ => throw new InvalidQuizException($"Неподдерживаемый тип вопроса «{type}».")
        };
    }

    private sealed record SnapshotQuestion(
        string Id,
        string Type,
        string Prompt,
        IReadOnlyList<string> Terms,
        IReadOnlyList<SnapshotChoice> Choices);

    private sealed record SnapshotChoice(string Id, string Text);
}
