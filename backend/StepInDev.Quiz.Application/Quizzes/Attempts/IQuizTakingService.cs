namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizTakingService
{
    Task<StudentTestDocument> GetStudentDocument(
        string code,
        Guid? attemptId = null,
        CancellationToken cancellationToken = default);

    Task<QuizImageData> GetImage(
        string code,
        string imageId,
        CancellationToken cancellationToken = default);

    Task<QuizGrade> Grade(
        string code,
        QuizSubmission submission,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default);

    Task SaveProgress(
        string code,
        QuizSubmission submission,
        string? clientIpAddress = null,
        CancellationToken cancellationToken = default);
}
