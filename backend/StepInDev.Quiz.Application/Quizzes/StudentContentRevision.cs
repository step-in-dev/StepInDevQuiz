using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
        return Compute(StudentContent.BuildCanonicalQuestions(quiz));
    }

    public static string Compute(IReadOnlyList<StudentQuestion> canonicalQuestions)
    {
        ArgumentNullException.ThrowIfNull(canonicalQuestions);

        var structure = canonicalQuestions
            .Select(question => new StudentQuestionStructure(
                question.Id,
                question.Type,
                question.Choices.Select(choice => choice.Id).ToList()))
            .ToList();

        var json = JsonSerializer.Serialize(structure, JsonOptions);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private sealed record StudentQuestionStructure(
        string Id,
        string Type,
        IReadOnlyList<string> ChoiceIds);
}
