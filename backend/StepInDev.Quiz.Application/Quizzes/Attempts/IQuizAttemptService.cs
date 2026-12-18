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
        Guid? runId = null,
        CancellationToken cancellationToken = default);

    Task<QuizAttemptDetail> GetDetail(
        Guid attemptId,
        CancellationToken cancellationToken = default);

    Task DeleteAttempt(Guid attemptId, CancellationToken cancellationToken = default);

    Task<int> DeleteAttempts(IReadOnlyList<Guid> attemptIds, CancellationToken cancellationToken = default);

    Task RenameAttempt(
        Guid attemptId,
        string fullName,
        CancellationToken cancellationToken = default);

    Task DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default);

    Task<QuizAttemptRegradeResult> OverrideQuestionGrade(
        Guid attemptId,
        Guid questionId,
        int? earnedPoints,
        CancellationToken cancellationToken = default);

    Task<AcceptOpenTextKeyResult> AcceptOpenTextAnswerForQuiz(
        Guid quizId,
        Guid questionId,
        string answerText,
        CancellationToken cancellationToken = default);
}
