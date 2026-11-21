namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizAttemptService
{
    Task<TakingSettingsResponse> GetTakingSettings(string code, CancellationToken cancellationToken = default);

    Task<CreateAttemptResponse> CreateAttempt(
        string code,
        CreateAttemptRequest request,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizAttemptSummary>> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default);

    Task<QuizAttemptDetail> GetDetail(
        Guid attemptId,
        CancellationToken cancellationToken = default);

    Task DeleteAttempt(Guid attemptId, CancellationToken cancellationToken = default);

    Task DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default);
}
