namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizRunService
{
    Task<QuizRunsOverview> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default);

    Task<QuizRunSummary> StartNewRun(
        Guid quizId,
        string? name,
        CancellationToken cancellationToken = default);

    Task RenameRun(
        Guid runId,
        string? name,
        CancellationToken cancellationToken = default);

    Task DeleteRun(
        Guid runId,
        CancellationToken cancellationToken = default);

    Task SetActiveRun(
        Guid runId,
        CancellationToken cancellationToken = default);

    Task MoveAttempt(
        Guid attemptId,
        Guid targetRunId,
        CancellationToken cancellationToken = default);

    Task<QuizRunSplitResult> SplitFromAttempt(
        Guid pivotAttemptId,
        string? name,
        CancellationToken cancellationToken = default);
}
