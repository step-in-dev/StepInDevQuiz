using System.Text.Json.Serialization;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Infrastructure.Persistence;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(IReadOnlyList<MarkScaleBand>))]
[JsonSerializable(typeof(List<MarkScaleBand>))]
internal sealed partial class MarkScaleBandsJsonContext : JsonSerializerContext;
