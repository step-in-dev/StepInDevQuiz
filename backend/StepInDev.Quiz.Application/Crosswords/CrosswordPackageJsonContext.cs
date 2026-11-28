using System.Text.Json.Serialization;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(CrosswordPackageDocument))]
[JsonSerializable(typeof(CrosswordPlacement))]
[JsonSerializable(typeof(List<string>))]
internal sealed partial class CrosswordPackageJsonContext : JsonSerializerContext;
