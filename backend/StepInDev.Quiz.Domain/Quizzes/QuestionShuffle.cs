using System.Text.Json.Serialization;

namespace StepInDev.Quiz.Domain.Quizzes;

/// <summary>
/// How Контроль orders questions for the student. Практика ignores this and keeps editor order.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<QuestionShuffle>))]
public enum QuestionShuffle
{
    /// <summary>Shuffle every question (default; today's behavior).</summary>
    [JsonStringEnumMemberName("all")]
    All = 0,

    /// <summary>Keep the editor's question order.</summary>
    [JsonStringEnumMemberName("none")]
    None = 1,

    /// <summary>Keep the sequence of point values; shuffle only within equal points.</summary>
    [JsonStringEnumMemberName("byPoints")]
    ByPoints = 2
}
