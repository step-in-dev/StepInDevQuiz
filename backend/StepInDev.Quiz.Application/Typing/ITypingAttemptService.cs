using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Typing;

public interface ITypingAttemptService
{
    Task<TypingTakingSettingsResponse> GetTakingSettings(
        string code,
        CancellationToken cancellationToken = default);

    Task<CreateAttemptResponse> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default);

    Task<bool> SaveProgress(
        string code,
        TypingProgressRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default);

    Task<TypingSubmitResponse> Submit(
        string code,
        TypingSubmitRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TypingAttemptSummary>> ListByTextId(
        Guid typingTextId,
        Guid? runId = null,
        CancellationToken cancellationToken = default);

    Task RenameAttempt(
        Guid attemptId,
        string fullName,
        CancellationToken cancellationToken = default);

    Task DeleteAttempt(
        Guid attemptId,
        CancellationToken cancellationToken = default);

    Task<int> DeleteAttempts(
        IReadOnlyList<Guid> attemptIds,
        CancellationToken cancellationToken = default);

    Task DeleteByTextId(
        Guid typingTextId,
        CancellationToken cancellationToken = default);
}
