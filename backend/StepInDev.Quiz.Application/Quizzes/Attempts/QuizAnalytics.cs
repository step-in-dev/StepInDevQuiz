using System.Text.Json.Serialization;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizAnalyticsReport(
    Guid QuizId,
    string Title,
    int SubmittedAttempts,
    DateTimeOffset? LatestSubmittedAt,
    IReadOnlyList<QuestionAnalytics> Questions);

public sealed record QuestionAnalytics(
    Guid QuestionId,
    int Number,
    string Prompt,
    string Type,
    bool IsDeleted,
    int SeenCount,
    int AnsweredCount,
    int CorrectCount,
    int WrongCount,
    int SkippedCount,
    int CorrectPercent,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    QuestionAnalyticsImage? Image = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<ChoiceFrequency>? Choices = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    OpenTextAnalytics? OpenText = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    MatchingAnalytics? Matching = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    OrderAnalytics? Order = null);

public sealed record QuestionAnalyticsImage(string Id, int Width, int Height);

public sealed record ChoiceFrequency(
    Guid ChoiceId,
    string Text,
    bool IsCorrect,
    int Count,
    int Percent);

public sealed record OpenTextAnalytics(
    string AcceptedAnswer,
    IReadOnlyList<WrongTextFrequency> WrongAnswers,
    int OtherWrongCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Input = null);

public sealed record WrongTextFrequency(string Text, int Count);

public sealed record MatchingAnalytics(IReadOnlyList<MatchingTermAnalytics> Terms);

public sealed record MatchingTermAnalytics(
    string Term,
    string ExpectedMatch,
    int CorrectCount,
    int WrongCount,
    IReadOnlyList<WrongTextFrequency> WrongMatches);

public sealed record OrderAnalytics(
    IReadOnlyList<string> CorrectSequence,
    IReadOnlyList<WrongSequenceFrequency> WrongSequences);

public sealed record WrongSequenceFrequency(IReadOnlyList<string> Sequence, int Count);
