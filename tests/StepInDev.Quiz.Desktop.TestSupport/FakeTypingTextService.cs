using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeTypingTextService : ITypingTextService
{
    private readonly Dictionary<Guid, TypingTextDetails> _items = [];
    private readonly BuiltInTypingTexts _builtIn = new();

    public IReadOnlyDictionary<Guid, TypingTextDetails> Items => _items;

    public int UpdateCallCount { get; private set; }

    public int FailNextUpdateCount { get; set; }

    public string UpdateFailureMessage { get; set; } = "Ошибка сохранения текста.";

    public Func<CancellationToken, Task>? BeforeUpdateAsync { get; set; }

    public Func<Guid, CancellationToken, Task>? BeforeGetByIdAsync { get; set; }

    public bool FailNextGetById { get; set; }

    public bool FailNextDuplicateBuiltIn { get; set; }

    public int FailNextDeleteCount { get; set; }

    public string DeleteFailureMessage { get; set; } = "Ошибка удаления текста.";

    public void Seed(TypingTextDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        _items[details.Id] = details;
    }

    public void RemoveTextsInFolder(Guid folderId)
    {
        foreach (var id in _items.Where(item => item.Value.FolderId == folderId).Select(item => item.Key).ToList())
        {
            _items.Remove(id);
        }
    }

    public Task<Guid> Create(
        string title,
        TypingLanguage language,
        string body,
        Guid? folderId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var text = TypingText.Create(title, language, body, folderId, TimeProvider.System);
        _items[text.Id] = new TypingTextDetails(
            text.Id,
            text.Title,
            text.Language,
            text.Body,
            text.Code,
            text.FolderId,
            text.CreatedAt,
            text.UpdatedAt,
            text.Mode,
            text.AllowHints);
        return Task.FromResult(text.Id);
    }

    public async Task Update(
        Guid id,
        string title,
        TypingLanguage language,
        string body,
        TypingMode mode = TypingMode.Practice,
        bool allowHints = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (BeforeUpdateAsync is not null)
        {
            await BeforeUpdateAsync(cancellationToken);
        }

        UpdateCallCount++;
        if (FailNextUpdateCount > 0)
        {
            FailNextUpdateCount--;
            throw new IOException(UpdateFailureMessage);
        }

        var existing = Require(id);
        var text = TypingText.Create(
            existing.Title,
            existing.Language,
            existing.Body,
            existing.FolderId,
            TimeProvider.System,
            existing.Code);
        text.Update(title, language, body, DateTimeOffset.UtcNow, mode, allowHints);
        _items[id] = existing with
        {
            Title = text.Title,
            Language = text.Language,
            Body = text.Body,
            Mode = text.Mode,
            AllowHints = text.AllowHints,
            UpdatedAt = text.UpdatedAt
        };
    }

    public Task<Guid> DuplicateBuiltIn(
        string builtInId,
        Guid? folderId,
        CancellationToken cancellationToken = default)
    {
        if (FailNextDuplicateBuiltIn)
        {
            FailNextDuplicateBuiltIn = false;
            throw new IOException("Не удалось дублировать текст.");
        }

        if (!_builtIn.TryGetById(builtInId, out var text))
        {
            throw new TypingTextNotFoundException($"Встроенный текст «{builtInId}» не найден.");
        }

        return Create(text.Title, text.Language, text.Body, folderId, cancellationToken);
    }

    public async Task<TypingTextDetails> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (BeforeGetByIdAsync is not null)
        {
            await BeforeGetByIdAsync(id, cancellationToken);
        }

        if (FailNextGetById)
        {
            FailNextGetById = false;
            throw new IOException("Текст не найден.");
        }

        return Require(id);
    }

    public Task<IReadOnlyList<TypingTextLibraryEntry>> ListLibrary(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<TypingTextLibraryEntry> entries = _items.Values
            .Select(item =>
            {
                var stats = TypingTextNormalizer.ComputeStats(item.Body);
                return new TypingTextLibraryEntry(
                    item.Id,
                    item.Title,
                    item.Language,
                    item.Code,
                    item.FolderId,
                    stats.CharCount,
                    stats.WordCount,
                    TypingReadiness.Check(item.Body, item.Language).IsReady,
                    item.CreatedAt,
                    item.UpdatedAt,
                    item.Mode,
                    item.AllowHints);
            })
            .ToList();
        return Task.FromResult(entries);
    }

    public Task Rename(Guid id, string title, CancellationToken cancellationToken = default)
    {
        var existing = Require(id);
        _items[id] = existing with { Title = title?.Trim() ?? string.Empty, UpdatedAt = DateTimeOffset.UtcNow };
        return Task.CompletedTask;
    }

    public Task MoveToFolder(Guid textId, Guid? folderId, CancellationToken cancellationToken = default)
    {
        var existing = Require(textId);
        _items[textId] = existing with { FolderId = folderId, UpdatedAt = DateTimeOffset.UtcNow };
        return Task.CompletedTask;
    }

    public Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (FailNextDeleteCount > 0)
        {
            FailNextDeleteCount--;
            throw new IOException(DeleteFailureMessage);
        }

        _items.Remove(id);
        return Task.CompletedTask;
    }

    public Task<string> RegenerateCode(Guid id, CancellationToken cancellationToken = default)
    {
        var existing = Require(id);
        var code = JoinCode.Generate();
        _items[id] = existing with { Code = code, UpdatedAt = DateTimeOffset.UtcNow };
        return Task.FromResult(code);
    }

    private TypingTextDetails Require(Guid id) =>
        _items.TryGetValue(id, out var details)
            ? details
            : throw new TypingTextNotFoundException(id);
}
