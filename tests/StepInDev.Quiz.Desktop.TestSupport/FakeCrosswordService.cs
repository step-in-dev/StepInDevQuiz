using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeCrosswordService : ICrosswordService
{
    private readonly Dictionary<Guid, CrosswordDetails> _items = [];
    private readonly BuiltInCrosswords _builtIn = new();

    public IReadOnlyDictionary<Guid, CrosswordDetails> Items => _items;

    public int RenameCallCount { get; private set; }

    public string? LastRenamedTitle { get; private set; }

    public Guid? LastCreatedFolderId { get; private set; }

    public int CreateCallCount { get; private set; }

    public int UpdateCallCount { get; private set; }

    public Guid? LastUpdatedId { get; private set; }

    public string? LastUpdatedTitle { get; private set; }

    public CrosswordLayout? LastUpdatedLayout { get; private set; }

    public int FailNextRenameCount { get; set; }

    public string RenameFailureMessage { get; set; } = "Ошибка сохранения";

    public TaskCompletionSource<bool>? RenameEntered { get; set; }

    public TaskCompletionSource<bool>? HoldRename { get; set; }

    public TaskCompletionSource<bool>? GetByIdEntered { get; set; }

    public Dictionary<Guid, TaskCompletionSource<bool>> GetByIdGates { get; } = [];

    public void Seed(CrosswordDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        _items[details.Id] = details;
    }

    public Task<Guid> Create(
        string title,
        Guid? folderId,
        CrosswordLayout layout,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastCreatedFolderId = folderId;
        CreateCallCount++;
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        _items[id] = new CrosswordDetails(
            id,
            title?.Trim() ?? string.Empty,
            JoinCode.Generate(),
            folderId,
            layout,
            now,
            now);
        return Task.FromResult(id);
    }

    public Task<Guid> DuplicateBuiltIn(
        string builtInId,
        Guid? folderId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_builtIn.TryGetById(builtInId, out var builtIn))
        {
            throw new CrosswordNotFoundException($"Встроенный кроссворд «{builtInId}» не найден.");
        }

        return Create(builtIn.Title, folderId, builtIn.Layout, cancellationToken);
    }

    public async Task<CrosswordDetails> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GetByIdEntered?.TrySetResult(true);
        if (GetByIdGates.TryGetValue(id, out var gate))
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        if (!_items.TryGetValue(id, out var details))
        {
            throw new CrosswordNotFoundException(id);
        }

        return details;
    }

    public Task Update(
        Guid id,
        string title,
        CrosswordLayout layout,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(layout);
        if (!_items.TryGetValue(id, out var details))
        {
            throw new CrosswordNotFoundException(id);
        }

        UpdateCallCount++;
        LastUpdatedId = id;
        LastUpdatedTitle = title;
        LastUpdatedLayout = layout;
        _items[id] = details with
        {
            Title = title?.Trim() ?? string.Empty,
            Layout = layout,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CrosswordLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<CrosswordLibraryEntry> list = _items.Values
            .Select(item => new CrosswordLibraryEntry(
                item.Id,
                item.Title,
                item.UpdatedAt,
                item.FolderId,
                item.CreatedAt,
                item.Code))
            .ToList();
        return Task.FromResult(list);
    }

    public async Task Rename(Guid id, string title, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RenameEntered?.TrySetResult(true);
        if (HoldRename is not null)
        {
            await HoldRename.Task;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (FailNextRenameCount > 0)
        {
            FailNextRenameCount--;
            throw new InvalidOperationException(RenameFailureMessage);
        }

        if (!_items.TryGetValue(id, out var details))
        {
            throw new CrosswordNotFoundException(id);
        }

        RenameCallCount++;
        LastRenamedTitle = title;
        _items[id] = details with
        {
            Title = title?.Trim() ?? string.Empty,
            UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    public Task MoveToFolder(Guid crosswordId, Guid? folderId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_items.TryGetValue(crosswordId, out var details))
        {
            throw new CrosswordNotFoundException(crosswordId);
        }

        _items[crosswordId] = details with { FolderId = folderId };
        return Task.CompletedTask;
    }

    public Task Delete(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _items.Remove(id);
        return Task.CompletedTask;
    }

    public Task<string> RegenerateCode(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_items.TryGetValue(id, out var details))
        {
            throw new CrosswordNotFoundException(id);
        }

        var code = JoinCode.Generate();
        _items[id] = details with { Code = code, UpdatedAt = DateTimeOffset.UtcNow };
        return Task.FromResult(code);
    }
}
