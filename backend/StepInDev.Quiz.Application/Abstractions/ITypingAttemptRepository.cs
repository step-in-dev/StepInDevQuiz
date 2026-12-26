using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Abstractions;

public interface ITypingAttemptRepository
{
    Task Add(TypingAttempt attempt, CancellationToken cancellationToken = default);

    Task<TypingAttempt?> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TypingAttemptSummary>> ListByTextId(
        Guid typingTextId,
        Guid? runId = null,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteById(Guid id, CancellationToken cancellationToken = default);

    Task<int> DeleteByIds(IReadOnlyList<Guid> ids, CancellationToken cancellationToken = default);

    Task<int> DeleteByTextId(Guid typingTextId, CancellationToken cancellationToken = default);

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
