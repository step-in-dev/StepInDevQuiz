using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

internal sealed class FakeCrosswordRepository : ICrosswordRepository
{
    private readonly Dictionary<Guid, Crossword> _items = [];
    private readonly Dictionary<Guid, CrosswordFolder> _folders = [];

    public Task Add(Crossword crossword, CancellationToken cancellationToken = default)
    {
        _items[crossword.Id] = crossword;
        return Task.CompletedTask;
    }

    public Task<Crossword?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        _items.TryGetValue(id, out var crossword);
        return Task.FromResult(crossword);
    }

    public Task<Crossword?> GetByCode(string code, CancellationToken cancellationToken = default)
    {
        var crossword = _items.Values.FirstOrDefault(item => item.Code == code);
        return Task.FromResult(crossword);
    }

    public Task<bool> IsCodeTaken(
        string code,
        Guid? exceptCrosswordId = null,
        CancellationToken cancellationToken = default)
    {
        var taken = _items.Values.Any(item =>
            item.Code == code && (exceptCrosswordId is null || item.Id != exceptCrosswordId));
        return Task.FromResult(taken);
    }

    public Task<IReadOnlyList<CrosswordLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CrosswordLibraryEntry> entries = _items.Values
            .OrderByDescending(item => item.UpdatedAt)
            .Select(item => new CrosswordLibraryEntry(
                item.Id,
                item.Title,
                item.UpdatedAt,
                item.FolderId,
                item.CreatedAt,
                item.Code))
            .ToList();
        return Task.FromResult(entries);
    }

    public Task AddFolder(CrosswordFolder folder, CancellationToken cancellationToken = default)
    {
        _folders[folder.Id] = folder;
        return Task.CompletedTask;
    }

    public Task<CrosswordFolder?> GetFolderById(Guid id, CancellationToken cancellationToken = default)
    {
        _folders.TryGetValue(id, out var folder);
        return Task.FromResult(folder);
    }

    public Task<CrosswordFolder?> FindFolderByName(string name, CancellationToken cancellationToken = default)
    {
        var folder = _folders.Values.FirstOrDefault(item => item.Name == name);
        return Task.FromResult(folder);
    }

    public Task<IReadOnlyList<CrosswordFolderSummary>> ListFolders(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CrosswordFolderSummary> folders = _folders.Values
            .OrderBy(folder => folder.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(folder => new CrosswordFolderSummary(folder.Id, folder.Name, folder.UpdatedAt))
            .ToList();
        return Task.FromResult(folders);
    }

    public Task Remove(Crossword crossword, CancellationToken cancellationToken = default)
    {
        _items.Remove(crossword.Id);
        return Task.CompletedTask;
    }

    public Task RemoveCrosswordsInFolder(Guid folderId, CancellationToken cancellationToken = default)
    {
        var ids = _items.Values
            .Where(item => item.FolderId == folderId)
            .Select(item => item.Id)
            .ToList();

        foreach (var id in ids)
        {
            _items.Remove(id);
        }

        return Task.CompletedTask;
    }

    public Task RemoveFolder(CrosswordFolder folder, CancellationToken cancellationToken = default)
    {
        _folders.Remove(folder.Id);
        return Task.CompletedTask;
    }

    public Task SaveChanges(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
