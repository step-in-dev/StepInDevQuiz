using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Abstractions;

public interface IQuizImageRepository
{
    Task<bool> Exists(string id, CancellationToken cancellationToken = default);

    Task AddIfMissing(QuizImage image, CancellationToken cancellationToken = default);

    Task<QuizImage?> GetById(string id, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, QuizImageMetadata>> GetMetadata(
        IEnumerable<string> ids,
        CancellationToken cancellationToken = default);

    Task PurgeUnreferenced(CancellationToken cancellationToken = default);
}
