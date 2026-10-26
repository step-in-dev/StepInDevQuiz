using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizImageService : IQuizImageService
{
    private readonly IQuizImageRepository _repository;
    private readonly TimeProvider _timeProvider;

    public QuizImageService(IQuizImageRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<QuizImageInfo> Store(byte[] data, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);

        var image = QuizImage.Create(data, _timeProvider.GetUtcNow());
        await _repository.AddIfMissing(image, cancellationToken);
        return new QuizImageInfo(image.Id, image.Width, image.Height);
    }

    public async Task<QuizImageData?> GetById(string id, CancellationToken cancellationToken = default)
    {
        if (!QuizImage.IsValidId(id) || id is null)
        {
            return null;
        }

        var image = await _repository.GetById(id, cancellationToken);
        return image is null
            ? null
            : new QuizImageData(image.Id, image.ContentType, image.Width, image.Height, image.Data);
    }

    public Task<IReadOnlyDictionary<string, QuizImageMetadata>> GetMetadata(
        IEnumerable<string> ids,
        CancellationToken cancellationToken = default)
    {
        return _repository.GetMetadata(ids, cancellationToken);
    }

    public Task PurgeUnreferenced(CancellationToken cancellationToken = default)
    {
        return _repository.PurgeUnreferenced(cancellationToken);
    }
}
