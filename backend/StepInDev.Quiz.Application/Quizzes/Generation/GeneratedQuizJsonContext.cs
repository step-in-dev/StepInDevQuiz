using System.Text.Json;
using System.Text.Json.Serialization;

namespace StepInDev.Quiz.Application.Quizzes;

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(GeneratedQuizDocument))]
internal sealed partial class GeneratedQuizJsonContext : JsonSerializerContext;
