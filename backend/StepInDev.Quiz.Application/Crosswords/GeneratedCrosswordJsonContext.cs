using System.Text.Json;
using System.Text.Json.Serialization;

namespace StepInDev.Quiz.Application.Crosswords;

internal sealed class GeneratedCrosswordDocument
{
    public string? Title { get; set; }

    public List<GeneratedCrosswordEntryDocument?>? Entries { get; set; }
}

internal sealed class GeneratedCrosswordEntryDocument
{
    public string? Word { get; set; }

    public string? Clue { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(GeneratedCrosswordDocument))]
internal sealed partial class GeneratedCrosswordJsonContext : JsonSerializerContext;
