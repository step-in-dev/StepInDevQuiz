using System.Text.Json.Serialization;

namespace StepInDev.Quiz.Application.Typing;

internal sealed record BuiltInTypingTextStorage(
    string Id,
    string Code,
    string Title,
    string Category,
    string Body);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(List<BuiltInTypingTextStorage>))]
internal sealed partial class BuiltInTypingTextsJsonContext : JsonSerializerContext;
