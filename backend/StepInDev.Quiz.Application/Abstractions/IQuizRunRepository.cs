using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Abstractions;

public interface IQuizRunRepository
{
    Task<QuizRun?> GetById(Guid runId, CancellationToken cancellationToken = default);

    Task<QuizRun?> GetActiveRun(Guid quizId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the quiz's active run, creating an implicit one when none exists.
    /// Concurrent first attempts race on the filtered unique active-run index;
    /// the loser re-reads and returns the winner's run.
    /// </summary>
    Task<QuizRun> EnsureActiveRun(
        Guid quizId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    Task<QuizRun> StartNewRun(
        Guid quizId,
        string? name,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes the run and (via FK cascade) its attempts. Returns false when missing.</summary>
    Task<bool> DeleteRun(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>Marks the given run as active for its quiz (deactivating any other). Returns false when missing.</summary>
    Task<bool> SetActiveRun(Guid runId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizRunListRow>> ListRunSummaries(
        Guid quizId,
        CancellationToken cancellationToken = default);

    Task MoveAttemptToRun(
        Guid attemptId,
        Guid targetRunId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically moves the specified attempts into <paramref name="targetRunId"/>.
    /// All attempts must belong to the target run's quiz; attempts already in the
    /// target run are skipped. Returns how many attempts actually moved.
    /// </summary>
    Task<int> MoveAttemptsToRun(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new run (non-active if an active run already exists; CreatedAt = earliest moved OpenedAt)
    /// and moves the specified attempts of one quiz into it atomically.
    /// </summary>
    Task<(QuizRun NewRun, int MovedCount, int SubmittedCount, DateTimeOffset? LatestActivityAt)>
        MoveAttemptsToNewRun(
            IReadOnlyList<Guid> attemptIds,
            string? name,
            DateTimeOffset now,
            CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves every attempt of the pivot's run opened at or after the pivot into a new run
    /// whose <c>CreatedAt</c> is the pivot's <c>OpenedAt</c>. The new run inherits the
    /// source run's active state.
    /// </summary>
    Task<(QuizRun NewRun, int MovedCount, int SubmittedCount, DateTimeOffset? LatestActivityAt)>
        SplitAttemptsToNewRun(
        Guid pivotAttemptId,
        string? name,
        CancellationToken cancellationToken = default);

    Task SaveChanges(CancellationToken cancellationToken = default);
}
