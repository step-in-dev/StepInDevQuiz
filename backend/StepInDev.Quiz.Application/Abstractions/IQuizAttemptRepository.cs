using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Abstractions;

public interface IQuizAttemptRepository
{
    Task Add(QuizAttempt attempt, CancellationToken cancellationToken = default);

    Task<QuizAttempt?> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizAttemptListRow>> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Submitted attempts with answer/grade/snapshot JSON for on-demand analytics.
    /// Does not project <c>FullName</c>, <c>ClientIpAddress</c>, or <c>FocusLossCount</c>.
    /// </summary>
    Task<IReadOnlyList<QuizAttemptSnapshotRow>> ListSubmittedDetailsByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizAttempt>> ListSubmittedByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteById(Guid id, CancellationToken cancellationToken = default);

    Task<int> DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default);

    Task SaveChanges(CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes live progress only while the row is still <see cref="QuizAttemptStatus.Opened"/>.
    /// Returns <see langword="false"/> when no row matched (submitted, missing, or foreign).
    /// <paramref name="currentQuestion"/> / <paramref name="questionCount"/> null preserves
    /// the existing column values; shrinking <paramref name="questionCount"/> alone clamps
    /// an oversized stored current question (same omit semantics as <c>QuizAttempt.SaveProgress</c>).
    /// </summary>
    Task<bool> TryUpdateProgressIfOpened(
        Guid id,
        int correct,
        int total,
        string answersJson,
        string gradeJson,
        string quizSnapshotJson,
        int? focusLossCount,
        DateTimeOffset progressUpdatedAt,
        string? clientIpAddress = null,
        int? currentQuestion = null,
        int? questionCount = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates <c>FullName</c> for an existing attempt regardless of status.
    /// Returns <see langword="false"/> when no row matched.
    /// </summary>
    Task<bool> TryUpdateFullName(
        Guid id,
        string fullName,
        CancellationToken cancellationToken = default);
}
