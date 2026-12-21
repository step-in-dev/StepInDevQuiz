using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Abstractions;

public interface IQuizAttemptRepository
{
    Task Add(QuizAttempt attempt, CancellationToken cancellationToken = default);

    Task<QuizAttempt?> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizAttemptListRow>> ListByQuizId(
        Guid quizId,
        Guid? runId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Submitted attempts with answer/grade/snapshot JSON for on-demand analytics.
    /// Does not project <c>FullName</c>, <c>ClientIpAddress</c>, or <c>FocusLossCount</c>.
    /// </summary>
    Task<IReadOnlyList<QuizAttemptSnapshotRow>> ListSubmittedDetailsByQuizId(
        Guid quizId,
        Guid? runId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizAttempt>> ListSubmittedByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteById(Guid id, CancellationToken cancellationToken = default);

    Task<int> DeleteByIds(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default);

    Task<int> DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default);

    Task SaveChanges(CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes live progress only while the row is still <see cref="QuizAttemptStatus.Opened"/>.
    /// Returns <see langword="false"/> when no row matched (submitted, missing, or foreign).
    /// Null <c>CurrentQuestion</c> / <c>QuestionCount</c> on <paramref name="progress"/> preserves
    /// the existing column values; shrinking <c>QuestionCount</c> alone clamps
    /// an oversized stored current question (same omit semantics as <c>QuizAttempt.SaveProgress</c>).
    /// </summary>
    Task<bool> TryUpdateProgressIfOpened(
        Guid id,
        QuizAttemptProgress progress,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates <c>FullName</c> for an existing attempt regardless of status.
    /// Returns <see langword="false"/> when no row matched.
    /// </summary>
    Task<bool> TryUpdateFullName(
        Guid id,
        string fullName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets <c>ClientHostName</c> when the attempt still has <paramref name="expectedIpAddress"/>.
    /// Returns <see langword="false"/> if missing, IP changed, or the same hostname is already stored.
    /// </summary>
    Task<bool> TryUpdateClientHostName(
        Guid id,
        string expectedIpAddress,
        string hostName,
        CancellationToken cancellationToken = default);
}
