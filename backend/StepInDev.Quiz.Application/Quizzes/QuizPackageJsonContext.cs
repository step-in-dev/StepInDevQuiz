using System.Text.Json.Serialization;

namespace StepInDev.Quiz.Application.Quizzes;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(QuizPackageDocument))]
internal sealed partial class QuizPackageJsonContext : JsonSerializerContext;
