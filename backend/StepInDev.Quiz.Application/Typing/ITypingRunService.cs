namespace StepInDev.Quiz.Application.Typing;

public interface ITypingRunService
{
    Task<TypingRunsOverview> ListByTextId(
        Guid typingTextId,
        CancellationToken cancellationToken = default);

    Task<TypingRunSummary> StartNewRun(
        Guid typingTextId,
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

    Task<int> MoveAttempts(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken = default);

    Task<TypingRunMoveResult> MoveAttemptsToNewRun(
        IReadOnlyList<Guid> attemptIds,
        string? name,
        CancellationToken cancellationToken = default);
}
