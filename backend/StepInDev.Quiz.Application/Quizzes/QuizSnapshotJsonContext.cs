using System.Text.Json.Serialization;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(QuizSnapshot))]
[JsonSerializable(typeof(QuizSubmission))]
[JsonSerializable(typeof(QuizGrade))]
[JsonSerializable(typeof(OpenTextRule))]
[JsonSerializable(typeof(OpenTextMode))]
public sealed partial class QuizSnapshotJsonContext : JsonSerializerContext;
