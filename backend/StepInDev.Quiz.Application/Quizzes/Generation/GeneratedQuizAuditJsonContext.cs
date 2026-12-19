using System.Text.Json;
using System.Text.Json.Serialization;

namespace StepInDev.Quiz.Application.Quizzes;

internal sealed record QuizAuditChoicePayload(
    string Text,
    string? Match = null,
    bool? IsCorrect = null);

internal sealed record QuizAuditOpenTextRulePayload(
    string Mode,
    bool? CaseSensitive = null,
    bool? IgnoreWhitespace = null,
    decimal? NumericTolerance = null,
    IReadOnlyList<string>? AdditionalAcceptedAnswers = null);

internal sealed record QuizAuditSourcePayload(
    string Prompt,
    string? AcceptedAnswer = null,
    IReadOnlyList<QuizAuditChoicePayload>? Choices = null);

internal sealed record QuizAuditRequestItem(
    int Number,
    string Type,
    string Prompt,
    string? AcceptedAnswer = null,
    QuizAuditOpenTextRulePayload? OpenTextRule = null,
    IReadOnlyList<QuizAuditChoicePayload>? Choices = null,
    QuizAuditSourcePayload? Source = null,
    string? ValidationError = null)
{
    public IReadOnlyList<string>? Warnings { get; init; }
}

internal sealed class QuizAuditResponseDocument
{
    [JsonPropertyName("results")]
    public List<QuizAuditResultDocument>? Results { get; set; }
}

internal sealed class QuizAuditResultDocument
{
    [JsonPropertyName("number")]
    public int Number { get; set; }

    [JsonPropertyName("ok")]
    public bool? Ok { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }

    [JsonPropertyName("prompt")]
    public string? Prompt { get; set; }

    [JsonPropertyName("acceptedAnswer")]
    public string? AcceptedAnswer { get; set; }

    [JsonPropertyName("openTextRule")]
    public GeneratedOpenTextRuleDocument? OpenTextRule { get; set; }

    [JsonPropertyName("choices")]
    public List<GeneratedChoiceDocument>? Choices { get; set; }

    [JsonPropertyName("tier")]
    public string? Tier { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    WriteIndented = false,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(List<QuizAuditRequestItem>))]
[JsonSerializable(typeof(QuizAuditResponseDocument))]
internal sealed partial class GeneratedQuizAuditJsonContext : JsonSerializerContext;
