namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizRunSummary(
    Guid Id,
    Guid QuizId,
    string Name,
    DateTimeOffset CreatedAt,
    bool IsActive,
    int AttemptCount,
    int SubmittedCount,
    DateTimeOffset? LatestActivityAt);

public sealed record QuizRunsOverview(
    IReadOnlyList<QuizRunSummary> Runs,
    DateTimeOffset? QuizLastAttemptAt);

public sealed record QuizRunMoveResult(
    QuizRunSummary NewRun,
    int MovedCount);
