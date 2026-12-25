using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed class EfCrosswordRepository : ICrosswordRepository
{
    private readonly QuizDbContext _db;

    public EfCrosswordRepository(QuizDbContext db)
    {
        _db = db;
    }

    public async Task Add(Crossword crossword, CancellationToken cancellationToken = default)
    {
        _db.Crosswords.Add(crossword);
        await SaveChanges(cancellationToken);
    }

    public Task<Crossword?> GetById(Guid id, CancellationToken cancellationToken = default) =>
        _db.Crosswords.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<Crossword?> GetByCode(string code, CancellationToken cancellationToken = default) =>
        _db.Crosswords.FirstOrDefaultAsync(item => item.Code == code, cancellationToken);

    public Task<bool> IsCodeTaken(string code, CancellationToken cancellationToken = default) =>
        _db.Crosswords.AsNoTracking().AnyAsync(item => item.Code == code, cancellationToken);

    public async Task<IReadOnlyList<CrosswordLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default)
    {
        var items = await _db.Crosswords
            .AsNoTracking()
            .Select(item => new CrosswordLibraryEntry(
                item.Id,
                item.Title,
                item.UpdatedAt,
                item.FolderId,
                item.CreatedAt,
                item.Code))
            .ToListAsync(cancellationToken);

        return items
            .OrderByDescending(item => item.UpdatedAt)
            .ToList();
    }

    public async Task AddFolder(CrosswordFolder folder, CancellationToken cancellationToken = default)
    {
        _db.CrosswordFolders.Add(folder);
        await SaveChanges(cancellationToken);
    }

    public Task<CrosswordFolder?> GetFolderById(Guid id, CancellationToken cancellationToken = default) =>
        _db.CrosswordFolders.FirstOrDefaultAsync(folder => folder.Id == id, cancellationToken);

    public Task<CrosswordFolder?> FindFolderByName(string name, CancellationToken cancellationToken = default) =>
        _db.CrosswordFolders.FirstOrDefaultAsync(folder => folder.Name == name, cancellationToken);

    public async Task<IReadOnlyList<CrosswordFolderSummary>> ListFolders(CancellationToken cancellationToken = default)
    {
        var folders = await _db.CrosswordFolders
            .AsNoTracking()
            .Select(folder => new CrosswordFolderSummary(folder.Id, folder.Name, folder.UpdatedAt))
            .ToListAsync(cancellationToken);

        return folders
            .OrderBy(folder => folder.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task Remove(Crossword crossword, CancellationToken cancellationToken = default)
    {
        _db.Crosswords.Remove(crossword);
        await SaveChanges(cancellationToken);
    }

    public async Task RemoveCrosswordsInFolder(Guid folderId, CancellationToken cancellationToken = default)
    {
        var items = await _db.Crosswords
            .Where(item => item.FolderId == folderId)
            .ToListAsync(cancellationToken);

        _db.Crosswords.RemoveRange(items);
        await SaveChanges(cancellationToken);
    }

    public async Task RemoveFolder(CrosswordFolder folder, CancellationToken cancellationToken = default)
    {
        _db.CrosswordFolders.Remove(folder);
        await SaveChanges(cancellationToken);
    }

    public async Task SaveChanges(CancellationToken cancellationToken = default)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await ThrowIfDuplicateFolderName(CancellationToken.None);
            throw;
        }
    }

    private async Task ThrowIfDuplicateFolderName(CancellationToken cancellationToken)
    {
        var pendingFolders = _db.ChangeTracker.Entries<CrosswordFolder>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToList();
        if (pendingFolders.Count == 0)
        {
            return;
        }

        var existingFolders = await _db.CrosswordFolders
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        foreach (var folder in pendingFolders)
        {
            var conflict = existingFolders.FirstOrDefault(existing =>
                existing.Id != folder.Id && existing.Name == folder.Name);
            if (conflict is not null)
            {
                throw new InvalidCrosswordException($"Папка «{folder.Name}» уже существует.");
            }
        }
    }
}
