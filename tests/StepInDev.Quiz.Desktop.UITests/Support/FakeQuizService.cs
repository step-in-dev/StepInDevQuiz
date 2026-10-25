using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal sealed class FakeQuizService : IQuizService
{
    private readonly Dictionary<Guid, QuizContent> _quizzes = [];

    public IReadOnlyDictionary<Guid, QuizContent> Quizzes => _quizzes;

    public int SaveCallCount { get; private set; }

    public QuizContent? LastSaved { get; private set; }

    public void Seed(QuizContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _quizzes[content.Id] = content;
    }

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
            .Select(content => new QuizLibraryEntry(content.Id, content.Title, content.UpdatedAt, FolderId: null))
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

        var code = StepInDev.Quiz.Domain.Quizzes.QuizCode.Generate();
        _quizzes[id] = content with { Code = code };
        return Task.FromResult(code);
    }
}
