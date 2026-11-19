using System.Text.Json.Serialization;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Infrastructure.Persistence;

internal sealed record CrosswordLayoutStorage(
    int Rows,
    int Columns,
    IReadOnlyList<CrosswordPlacement> Placements);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(CrosswordLayoutStorage))]
[JsonSerializable(typeof(CrosswordPlacement))]
internal sealed partial class CrosswordLayoutJsonContext : JsonSerializerContext;
