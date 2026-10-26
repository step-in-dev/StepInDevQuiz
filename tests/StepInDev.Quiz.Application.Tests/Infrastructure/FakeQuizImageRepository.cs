using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

internal sealed class FakeQuizImageRepository : IQuizImageRepository
{
    private readonly Dictionary<string, QuizImage> _images = new(StringComparer.Ordinal);

    public void Seed(QuizImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        _images[image.Id] = image;
    }

    public Task<bool> Exists(string id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_images.ContainsKey(id));
    }

    public Task AddIfMissing(QuizImage image, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        _images.TryAdd(image.Id, image);
        return Task.CompletedTask;
    }

    public Task<QuizImage?> GetById(string id, CancellationToken cancellationToken = default)
    {
        _images.TryGetValue(id, out var image);
        return Task.FromResult(image);
    }

    public Task<IReadOnlyDictionary<string, QuizImageMetadata>> GetMetadata(
        IEnumerable<string> ids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var result = new Dictionary<string, QuizImageMetadata>(StringComparer.Ordinal);
        foreach (var id in ids.Distinct(StringComparer.Ordinal))
        {
            if (_images.TryGetValue(id, out var image))
            {
                result[id] = new QuizImageMetadata(image.Id, image.ContentType, image.Width, image.Height);
            }
        }

        return Task.FromResult<IReadOnlyDictionary<string, QuizImageMetadata>>(result);
    }

    public Task PurgeUnreferenced(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
