using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal sealed class FakeQuizImageService : IQuizImageService
{
    public Task<QuizImageInfo> Store(byte[] data, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        var image = QuizImage.Create(data, DateTimeOffset.UtcNow);
        return Task.FromResult(new QuizImageInfo(image.Id, image.Width, image.Height));
    }

    public Task<QuizImageData?> GetById(string id, CancellationToken cancellationToken = default) =>
        Task.FromResult<QuizImageData?>(null);

    public Task<IReadOnlyDictionary<string, QuizImageMetadata>> GetMetadata(
        IEnumerable<string> ids,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, QuizImageMetadata>>(
            new Dictionary<string, QuizImageMetadata>(StringComparer.Ordinal));

    public Task PurgeUnreferenced(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
