using System.Text.Json.Serialization;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

internal sealed record BuiltInCrosswordStorage(
    string Id,
    string Code,
    string Title,
    string Source,
    int Rows,
    int Columns,
    IReadOnlyList<CrosswordPlacement> Placements);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<BuiltInCrosswordStorage>))]
[JsonSerializable(typeof(CrosswordPlacement))]
internal sealed partial class BuiltInCrosswordsJsonContext : JsonSerializerContext;
