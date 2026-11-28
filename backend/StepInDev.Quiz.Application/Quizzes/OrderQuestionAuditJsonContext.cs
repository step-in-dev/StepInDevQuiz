using System.Text.Json;
using System.Text.Json.Serialization;

namespace StepInDev.Quiz.Application.Quizzes;

internal sealed record OrderAuditRequestItem(
    int Number,
    string Prompt,
    IReadOnlyList<string> Steps,
    string? SourcePrompt = null,
    IReadOnlyList<string>? SourceSteps = null);

internal sealed class OrderAuditResponseDocument
{
    [JsonPropertyName("results")]
    public List<OrderAuditResultDocument>? Results { get; set; }
}

internal sealed class OrderAuditResultDocument
{
    [JsonPropertyName("number")]
    public int Number { get; set; }

    [JsonPropertyName("ambiguous")]
    public bool Ambiguous { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }

    [JsonPropertyName("prompt")]
    public string? Prompt { get; set; }

    [JsonPropertyName("choices")]
    public List<GeneratedChoiceDocument>? Choices { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(List<OrderAuditRequestItem>))]
[JsonSerializable(typeof(OrderAuditResponseDocument))]
internal sealed partial class OrderQuestionAuditJsonContext : JsonSerializerContext;
