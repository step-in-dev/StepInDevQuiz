using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Abstractions;

public sealed record TypingAttemptListRow(
    Guid Id,
    string FullName,
    QuizAttemptStatus Status,
    DateTimeOffset OpenedAt,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ProgressUpdatedAt,
    int? TypedChars,
    int? TotalChars,
    int? ElapsedMs,
    int? ErrorCount,
    int? Cpm,
    double? Accuracy,
    string? WeakChars,
    string? ClientIpAddress,
    string? ClientHostName,
    Guid RunId);

public sealed record TypingRunListRow(
    Guid Id,
    Guid TypingTextId,
    string Name,
    DateTimeOffset CreatedAt,
    bool IsActive,
    int AttemptCount,
    int SubmittedCount,
    DateTimeOffset? LatestActivityAt);

public interface ITypingAttemptRepository
{
    Task Add(TypingAttempt attempt, CancellationToken cancellationToken = default);

    Task<TypingAttempt?> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TypingAttemptListRow>> ListByTextId(
        Guid typingTextId,
        Guid? runId = null,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteById(Guid id, CancellationToken cancellationToken = default);

    Task<int> DeleteByIds(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default);

    Task<int> DeleteByTextId(Guid typingTextId, CancellationToken cancellationToken = default);

    Task SaveChanges(CancellationToken cancellationToken = default);

    Task<bool> TryUpdateProgressIfOpened(
        Guid id,
        int typedChars,
        int totalChars,
        DateTimeOffset timestamp,
        string? clientIpAddress,
        CancellationToken cancellationToken = default);

    Task<bool> TrySubmitIfOpened(
        TypingAttempt attempt,
        CancellationToken cancellationToken = default);

    Task<bool> TryUpdateFullName(
        Guid id,
        string fullName,
        CancellationToken cancellationToken = default);

    Task<bool> TryUpdateClientHostName(
        Guid id,
        string expectedIpAddress,
        string hostName,
        CancellationToken cancellationToken = default);
}
