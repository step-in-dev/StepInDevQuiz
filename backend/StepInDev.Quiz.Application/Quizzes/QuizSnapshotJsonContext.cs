using System.Text.Json.Serialization;

namespace StepInDev.Quiz.Application.Quizzes;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(QuizSnapshot))]
[JsonSerializable(typeof(QuizSubmission))]
[JsonSerializable(typeof(QuizGrade))]
public sealed partial class QuizSnapshotJsonContext : JsonSerializerContext;
