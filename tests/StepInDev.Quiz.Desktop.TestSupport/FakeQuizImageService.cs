using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeQuizImageService : IQuizImageService
{
    private readonly Dictionary<string, QuizImageData> _images = new(StringComparer.Ordinal);
    private readonly List<string> _requestedIds = [];

    public IReadOnlyList<string> RequestedIds => _requestedIds;

    public void Seed(QuizImageData image)
    {
        ArgumentNullException.ThrowIfNull(image);
        _images[image.Id] = image;
    }

    public Task<QuizImageInfo> Store(byte[] data, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        var image = QuizImage.Create(data, DateTimeOffset.UtcNow);
        var stored = new QuizImageData(image.Id, image.ContentType, image.Width, image.Height, image.Data);
        _images[image.Id] = stored;
        return Task.FromResult(new QuizImageInfo(image.Id, image.Width, image.Height));
    }

    public Task<QuizImageData?> GetById(string id, CancellationToken cancellationToken = default)
    {
        _requestedIds.Add(id);
        _images.TryGetValue(id, out var image);
        return Task.FromResult(image);
    }

    public Task<IReadOnlyDictionary<string, QuizImageMetadata>> GetMetadata(
        IEnumerable<string> ids,
        CancellationToken cancellationToken = default)
    {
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

    public Task PurgeUnreferenced(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
