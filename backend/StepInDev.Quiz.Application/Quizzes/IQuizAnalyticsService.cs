namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizAnalyticsService
{
    Task<QuizAnalyticsReport> GetReport(Guid quizId, CancellationToken cancellationToken = default);

    Task<QuizImageData> GetImage(
        Guid quizId,
        string imageId,
        CancellationToken cancellationToken = default);
}
