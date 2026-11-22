using System.Text.Json.Serialization;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Hosting;

public sealed record HealthStatusResponse(string Status);

public sealed record ApiErrorResponse(string Error);

public sealed record QuizNotReadyIssueResponse(Guid? QuestionId, int? QuestionNumber, string Message);

public sealed record QuizNotReadyErrorResponse(string Error, IReadOnlyList<QuizNotReadyIssueResponse> Issues);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(StudentTestDocument))]
[JsonSerializable(typeof(StudentCrosswordDocument))]
[JsonSerializable(typeof(StudentCrosswordPlacement))]
[JsonSerializable(typeof(QuizSubmission))]
[JsonSerializable(typeof(QuizGrade))]
[JsonSerializable(typeof(TakingSettingsResponse))]
[JsonSerializable(typeof(CreateAttemptRequest))]
[JsonSerializable(typeof(CreateAttemptResponse))]
[JsonSerializable(typeof(HealthStatusResponse))]
[JsonSerializable(typeof(ApiErrorResponse))]
[JsonSerializable(typeof(QuizNotReadyErrorResponse))]
[JsonSerializable(typeof(QuestionShuffle))]
internal sealed partial class HostingJsonSerializerContext : JsonSerializerContext;
