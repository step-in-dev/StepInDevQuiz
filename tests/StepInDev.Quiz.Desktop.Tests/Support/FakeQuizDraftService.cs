using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeQuizDraftService : IQuizDraftService
{
    private readonly Dictionary<Guid, QuizDraft> _drafts = [];
    private readonly Dictionary<Guid, Guid?> _folderIds = [];

    public IReadOnlyDictionary<Guid, QuizDraft> Drafts => _drafts;

    public int SaveCallCount { get; private set; }

    public QuizDraft? LastSaved { get; private set; }

    public int FailNextSaveCount { get; set; }

    public string SaveFailureMessage { get; set; } = "Ошибка сохранения";

    public void Seed(QuizDraft draft, Guid? folderId = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        _drafts[draft.Id] = draft;
        _folderIds[draft.Id] = folderId;
    }

    public Task<Guid> Create(Guid? folderId = null, CancellationToken cancellationToken = default)
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        _drafts[id] = new QuizDraft(id, "Новый квиз", "AAAA2B", now, now, []);
        return Task.FromResult(id);
    }

    public Task Save(QuizDraft draft, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);
        cancellationToken.ThrowIfCancellationRequested();
        if (FailNextSaveCount > 0)
        {
            FailNextSaveCount--;
            throw new InvalidOperationException(SaveFailureMessage);
        }

        SaveCallCount++;
        LastSaved = draft;
        _drafts[draft.Id] = draft;
        return Task.CompletedTask;
    }

    public Task<QuizDraft> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_drafts.TryGetValue(id, out var draft))
        {
            throw new KeyNotFoundException($"Quiz {id} was not found.");
        }

        return Task.FromResult(draft);
    }

    public Task<IReadOnlyList<QuizSummary>> List(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<QuizSummary> list = _drafts.Values
            .Select(draft => new QuizSummary(draft.Id, draft.Title, draft.UpdatedAt))
            .ToList();
        return Task.FromResult(list);
    }

    public Task<IReadOnlyList<QuizLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<QuizLibraryEntry> list = _drafts.Values
            .Select(draft => new QuizLibraryEntry(
                draft.Id,
                draft.Title,
                draft.UpdatedAt,
                _folderIds.GetValueOrDefault(draft.Id)))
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
        if (!_drafts.TryGetValue(id, out var draft))
        {
            throw new KeyNotFoundException($"Quiz {id} was not found.");
        }

        var code = StepInDev.Quiz.Domain.Quizzes.QuizCode.Generate();
        _drafts[id] = draft with { Code = code };
        return Task.FromResult(code);
    }
}
