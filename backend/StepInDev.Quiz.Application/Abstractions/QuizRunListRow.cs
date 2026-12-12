namespace StepInDev.Quiz.Application.Abstractions;

public sealed record QuizRunListRow(
    Guid Id,
    Guid QuizId,
    string Name,
    DateTimeOffset CreatedAt,
    bool IsActive,
    int AttemptCount,
    int SubmittedCount,
    DateTimeOffset? LatestActivityAt);
