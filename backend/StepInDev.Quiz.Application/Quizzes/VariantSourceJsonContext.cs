using System.Text.Json.Serialization;

namespace StepInDev.Quiz.Application.Quizzes;

internal sealed record VariantSourceChoicePayload(string Text, string? Match = null, bool? IsCorrect = null);

internal sealed record VariantSourceQuestionPayload(
    int Number,
    string Type,
    string Prompt,
    string? AcceptedAnswer = null,
    IReadOnlyList<VariantSourceChoicePayload>? Choices = null);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(List<VariantSourceQuestionPayload>))]
internal sealed partial class VariantSourceJsonContext : JsonSerializerContext;
