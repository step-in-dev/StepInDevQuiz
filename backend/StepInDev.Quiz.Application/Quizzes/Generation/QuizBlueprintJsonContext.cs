using System.Text.Json;
using System.Text.Json.Serialization;

namespace StepInDev.Quiz.Application.Quizzes;

internal sealed class QuizBlueprintDocument
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("materialFiles")]
    public List<string>? MaterialFiles { get; set; }

    [JsonPropertyName("slots")]
    public List<QuizBlueprintSlotDocument>? Slots { get; set; }
}

internal sealed class QuizBlueprintSlotDocument
{
    [JsonPropertyName("number")]
    public int? Number { get; set; }

    [JsonPropertyName("focus")]
    public string? Focus { get; set; }
}

internal sealed class VariantResearchDocument
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("materialFiles")]
    public List<string>? MaterialFiles { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(QuizBlueprintDocument))]
[JsonSerializable(typeof(VariantResearchDocument))]
internal sealed partial class QuizBlueprintJsonContext : JsonSerializerContext;
