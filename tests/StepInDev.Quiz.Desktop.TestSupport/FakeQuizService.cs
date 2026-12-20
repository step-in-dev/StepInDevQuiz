using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeQuizService : IQuizService
{
    private readonly Dictionary<Guid, QuizContent> _quizzes = [];
    private readonly Dictionary<Guid, Guid?> _folderIds = [];
    private readonly Dictionary<Guid, DateTimeOffset?> _lastAttemptAt = [];

    public IReadOnlyDictionary<Guid, QuizContent> Quizzes => _quizzes;

    public int SaveCallCount { get; private set; }

    public int MoveToFolderCallCount { get; private set; }

    public QuizContent? LastSaved { get; private set; }

    public int FailNextSaveCount { get; set; }

    public Func<CancellationToken, Task>? BeforeSaveAsync { get; set; }

    public Func<Guid, CancellationToken, Task>? BeforeGetByIdAsync { get; set; }

    public Func<Task>? AfterDeleteAsync { get; set; }

    public string SaveFailureMessage { get; set; } = "Ошибка сохранения";

    public Guid? GetFolderId(Guid quizId) => _folderIds.GetValueOrDefault(quizId);

    public void Seed(QuizContent content, Guid? folderId = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        _quizzes[content.Id] = content;
        _folderIds[content.Id] = folderId;
    }

    public void SeedLastAttemptAt(Guid quizId, DateTimeOffset? lastAttemptAt) =>
        _lastAttemptAt[quizId] = lastAttemptAt;

    public Task<Guid> Create(Guid? folderId = null, CancellationToken cancellationToken = default)
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        _quizzes[id] = new QuizContent(id, "Новый квиз", "AAAA2B", now, now, []);
        return Task.FromResult(id);
    }

    public async Task Save(QuizContent content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        cancellationToken.ThrowIfCancellationRequested();
        if (BeforeSaveAsync is not null)
        {
            await BeforeSaveAsync(cancellationToken);
        }

        if (FailNextSaveCount > 0)
        {
            FailNextSaveCount--;
            throw new InvalidOperationException(SaveFailureMessage);
        }

        if (!_quizzes.ContainsKey(content.Id))
        {
            throw new QuizNotFoundException(content.Id);
        }

        SaveCallCount++;
        LastSaved = content;
        _quizzes[content.Id] = content;
    }

    public async Task<QuizContent> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (BeforeGetByIdAsync is not null)
        {
            await BeforeGetByIdAsync(id, cancellationToken);
        }

        if (!_quizzes.TryGetValue(id, out var content))
        {
            throw new KeyNotFoundException($"Quiz {id} was not found.");
        }

        return content;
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
            .Select(content => new QuizLibraryEntry(
                content.Id,
                content.Title,
                content.UpdatedAt,
                _folderIds.GetValueOrDefault(content.Id),
                content.CreatedAt,
                content.Code,
                content.Mode,
                _lastAttemptAt.GetValueOrDefault(content.Id),
                QuizContentReadiness.Evaluate(content).Count == 0))
            .ToList();
        return Task.FromResult(list);
    }

    public Task MoveToFolder(Guid quizId, Guid? folderId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_quizzes.ContainsKey(quizId))
        {
            throw new KeyNotFoundException($"Quiz {quizId} was not found.");
        }

        MoveToFolderCallCount++;
        _folderIds[quizId] = folderId;
        return Task.CompletedTask;
    }

    public async Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _quizzes.Remove(id);
        _folderIds.Remove(id);
        _lastAttemptAt.Remove(id);
        if (AfterDeleteAsync is not null)
        {
            await AfterDeleteAsync();
        }
    }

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
