using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeQuizService : IQuizService
{
    private readonly Dictionary<Guid, QuizContent> _quizzes = [];
    private readonly Dictionary<Guid, Guid?> _folderIds = [];
    private readonly Dictionary<Guid, (int Count, DateTimeOffset? LastAt)> _attemptStats = [];

    public IReadOnlyDictionary<Guid, QuizContent> Quizzes => _quizzes;

    public int SaveCallCount { get; private set; }

    public QuizContent? LastSaved { get; private set; }

    public int FailNextSaveCount { get; set; }

    public string SaveFailureMessage { get; set; } = "Ошибка сохранения";

    public void Seed(QuizContent content, Guid? folderId = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        _quizzes[content.Id] = content;
        _folderIds[content.Id] = folderId;
    }

    public void SeedAttemptStats(Guid quizId, int attemptCount, DateTimeOffset? lastAttemptAt) =>
        _attemptStats[quizId] = (attemptCount, lastAttemptAt);

    public Task<Guid> Create(Guid? folderId = null, CancellationToken cancellationToken = default)
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        _quizzes[id] = new QuizContent(id, "Новый квиз", "AAAA2B", now, now, []);
        return Task.FromResult(id);
    }

    public Task Save(QuizContent content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        cancellationToken.ThrowIfCancellationRequested();
        if (FailNextSaveCount > 0)
        {
            FailNextSaveCount--;
            throw new InvalidOperationException(SaveFailureMessage);
        }

        SaveCallCount++;
        LastSaved = content;
        _quizzes[content.Id] = content;
        return Task.CompletedTask;
    }

    public Task<QuizContent> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_quizzes.TryGetValue(id, out var content))
        {
            throw new KeyNotFoundException($"Quiz {id} was not found.");
        }

        return Task.FromResult(content);
    }

    public Task<IReadOnlyList<QuizSummary>> List(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<QuizSummary> list = _quizzes.Values
            .Select(content => new QuizSummary(content.Id, content.Title, content.UpdatedAt))
            .ToList();
        return Task.FromResult(list);
    }

    public Task<IReadOnlyList<QuizLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<QuizLibraryEntry> list = _quizzes.Values
            .Select(content =>
            {
                var stats = _attemptStats.GetValueOrDefault(content.Id);
                return new QuizLibraryEntry(
                    content.Id,
                    content.Title,
                    content.UpdatedAt,
                    _folderIds.GetValueOrDefault(content.Id),
                    content.CreatedAt,
                    content.Code,
                    content.Mode,
                    content.Questions.Count,
                    stats.Count,
                    stats.LastAt);
            })
            .ToList();
        return Task.FromResult(list);
    }

    public Task MoveToFolder(Guid quizId, Guid? folderId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task Delete(Guid id, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<string> RegenerateCode(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_quizzes.TryGetValue(id, out var content))
        {
            throw new KeyNotFoundException($"Quiz {id} was not found.");
        }

        var code = StepInDev.Quiz.Domain.JoinCode.Generate();
        _quizzes[id] = content with { Code = code };
        return Task.FromResult(code);
    }
}
