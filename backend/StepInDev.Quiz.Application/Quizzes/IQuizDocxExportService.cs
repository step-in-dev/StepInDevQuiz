namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizDocxExportService
{
    Task<byte[]> Export(Guid quizId, CancellationToken cancellationToken = default);
}
