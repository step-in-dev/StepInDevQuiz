using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

internal sealed class FakeTypingTextRepository : ITypingTextRepository
{
    private readonly Dictionary<Guid, TypingText> _items = [];
    private readonly Dictionary<Guid, TypingFolder> _folders = [];
    private TypingCatalogConfig? _catalog;

    public Task Add(TypingText text, CancellationToken cancellationToken = default)
    {
        _items[text.Id] = text;
        return Task.CompletedTask;
    }

    public Task<TypingText?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        _items.TryGetValue(id, out var text);
        return Task.FromResult(text);
    }

    public Task<TypingText?> GetByCode(string code, CancellationToken cancellationToken = default)
    {
        var text = _items.Values.FirstOrDefault(item => item.Code == code);
        return Task.FromResult(text);
    }

    public Task<bool> IsCodeTaken(
        string code,
        Guid? exceptTypingTextId = null,
        CancellationToken cancellationToken = default)
    {
        var taken = _items.Values.Any(item =>
            item.Code == code && (exceptTypingTextId is null || item.Id != exceptTypingTextId));
        return Task.FromResult(taken);
    }

    public Task<IReadOnlyList<TypingTextLibraryEntry>> ListLibrary(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TypingTextLibraryEntry> entries = _items.Values
            .OrderByDescending(item => item.UpdatedAt)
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
                    TypingReadiness.Check(item).IsReady,
                    item.CreatedAt,
                    item.UpdatedAt);
            })
            .ToList();
        return Task.FromResult(entries);
    }

    public Task<IReadOnlyList<TypingText>> ListAllCustom(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TypingText> items = _items.Values.ToList();
        return Task.FromResult(items);
    }

    public Task AddFolder(TypingFolder folder, CancellationToken cancellationToken = default)
    {
        if (_folders.Values.Any(existing => existing.Name == folder.Name))
        {
            throw new InvalidTypingTextException($"Папка «{folder.Name}» уже существует.");
        }

        _folders[folder.Id] = folder;
        return Task.CompletedTask;
    }

    public Task<TypingFolder?> GetFolderById(Guid id, CancellationToken cancellationToken = default)
    {
        _folders.TryGetValue(id, out var folder);
        return Task.FromResult(folder);
    }

    public Task<TypingFolder?> FindFolderByName(string name, CancellationToken cancellationToken = default)
    {
        var folder = _folders.Values.FirstOrDefault(item => item.Name == name);
        return Task.FromResult(folder);
    }

    public Task<IReadOnlyList<TypingFolderSummary>> ListFolders(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TypingFolderSummary> folders = _folders.Values
            .OrderBy(folder => folder.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(folder => new TypingFolderSummary(folder.Id, folder.Name, folder.UpdatedAt))
            .ToList();
        return Task.FromResult(folders);
    }

    public Task Remove(TypingText text, CancellationToken cancellationToken = default)
    {
        _items.Remove(text.Id);
        return Task.CompletedTask;
    }

    public Task RemoveTextsInFolder(Guid folderId, CancellationToken cancellationToken = default)
    {
        foreach (var id in _items.Values.Where(item => item.FolderId == folderId).Select(item => item.Id).ToList())
        {
            _items.Remove(id);
        }

        return Task.CompletedTask;
    }

    public Task RemoveFolder(TypingFolder folder, CancellationToken cancellationToken = default)
    {
        _folders.Remove(folder.Id);
        return Task.CompletedTask;
    }

    public Task<TypingCatalogConfig?> GetCatalogConfig(CancellationToken cancellationToken = default) =>
        Task.FromResult(_catalog);

    public Task AddCatalogConfig(TypingCatalogConfig config, CancellationToken cancellationToken = default)
    {
        if (_catalog is not null)
        {
            throw new InvalidTypingTextException("Свободный тренажёр уже создан.");
        }

        _catalog = config;
        return Task.CompletedTask;
    }

    public Task<bool> IsCatalogCodeTaken(string code, CancellationToken cancellationToken = default) =>
        Task.FromResult(_catalog is not null && _catalog.Code == code);

    public Task SaveChanges(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
