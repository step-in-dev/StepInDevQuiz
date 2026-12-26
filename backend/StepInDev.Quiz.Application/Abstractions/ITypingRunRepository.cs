using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Abstractions;

public interface ITypingRunRepository
{
    Task<TypingRun?> GetById(Guid runId, CancellationToken cancellationToken = default);

    Task<TypingRun?> GetActiveRun(Guid typingTextId, CancellationToken cancellationToken = default);

    Task<TypingRun> EnsureActiveRun(
        Guid typingTextId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    Task<TypingRun> StartNewRun(
        Guid typingTextId,
        string? name,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteRun(Guid runId, CancellationToken cancellationToken = default);

    Task<bool> SetActiveRun(Guid runId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TypingRunListRow>> ListRunSummaries(
        Guid typingTextId,
        CancellationToken cancellationToken = default);

    Task<int> MoveAttemptsToRun(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken = default);

    Task<(TypingRun NewRun, int MovedCount, int SubmittedCount, DateTimeOffset? LatestActivityAt)>
        MoveAttemptsToNewRun(
            IReadOnlyList<Guid> attemptIds,
            string? name,
            CancellationToken cancellationToken = default);

    Task SaveChanges(CancellationToken cancellationToken = default);
}
