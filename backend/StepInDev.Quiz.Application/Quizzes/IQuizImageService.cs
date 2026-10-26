namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizImageService
{
    Task<QuizImageInfo> Store(byte[] data, CancellationToken cancellationToken = default);

    Task<QuizImageData?> GetById(string id, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, QuizImageMetadata>> GetMetadata(
        IEnumerable<string> ids,
        CancellationToken cancellationToken = default);

    Task PurgeUnreferenced(CancellationToken cancellationToken = default);
}
