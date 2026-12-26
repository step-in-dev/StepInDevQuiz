using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed class EfTypingTextRepository : ITypingTextRepository
{
    private readonly QuizDbContext _db;

    public EfTypingTextRepository(QuizDbContext db)
    {
        _db = db;
    }

    public async Task Add(TypingText text, CancellationToken cancellationToken = default)
    {
        _db.TypingTexts.Add(text);
        await SaveChanges(cancellationToken);
    }

    public Task<TypingText?> GetById(Guid id, CancellationToken cancellationToken = default) =>
        _db.TypingTexts.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<TypingText?> GetByCode(string code, CancellationToken cancellationToken = default) =>
        _db.TypingTexts.FirstOrDefaultAsync(item => item.Code == code, cancellationToken);

    public async Task<IReadOnlyList<TypingTextLibraryEntry>> ListLibrary(
        CancellationToken cancellationToken = default)
    {
        var items = await _db.TypingTexts.AsNoTracking().ToListAsync(cancellationToken);
        // SQLite cannot translate MAX/ORDER BY over DateTimeOffset; aggregate attempts in memory.
        var attempts = await _db.TypingAttempts
            .AsNoTracking()
            .Select(attempt => new AttemptActivityRow(attempt.TypingTextId, attempt.SubmittedAt ?? attempt.OpenedAt))
            .ToListAsync(cancellationToken);

        var lastAttemptByText = new Dictionary<Guid, DateTimeOffset>();
        foreach (var attempt in attempts)
        {
            if (!lastAttemptByText.TryGetValue(attempt.TypingTextId, out var existing)
                || attempt.ActivityAt > existing)
            {
                lastAttemptByText[attempt.TypingTextId] = attempt.ActivityAt;
            }
        }

        return items
            .OrderByDescending(item => item.UpdatedAt)
            .Select(item =>
            {
                var stats = TypingTextNormalizer.ComputeStats(item.Body);
                var lastAt = lastAttemptByText.TryGetValue(item.Id, out var found) ? found : (DateTimeOffset?)null;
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
                    item.UpdatedAt,
                    item.Mode,
                    lastAt);
            })
            .ToList();
    }

    public async Task<IReadOnlyList<TypingText>> ListAllCustom(
        CancellationToken cancellationToken = default) =>
        await _db.TypingTexts.AsNoTracking().ToListAsync(cancellationToken);

    public async Task AddFolder(TypingFolder folder, CancellationToken cancellationToken = default)
    {
        _db.TypingFolders.Add(folder);
        await SaveChanges(cancellationToken);
    }

    public Task<TypingFolder?> GetFolderById(Guid id, CancellationToken cancellationToken = default) =>
        _db.TypingFolders.FirstOrDefaultAsync(folder => folder.Id == id, cancellationToken);

    public Task<TypingFolder?> FindFolderByName(string name, CancellationToken cancellationToken = default) =>
        _db.TypingFolders.FirstOrDefaultAsync(folder => folder.Name == name, cancellationToken);

    public async Task<IReadOnlyList<TypingFolderSummary>> ListFolders(
        CancellationToken cancellationToken = default)
    {
        var folders = await _db.TypingFolders
            .AsNoTracking()
            .Select(folder => new TypingFolderSummary(folder.Id, folder.Name, folder.UpdatedAt))
            .ToListAsync(cancellationToken);

        return folders
            .OrderBy(folder => folder.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task Remove(TypingText text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await _db.TypingAttempts
            .Where(attempt => attempt.TypingTextId == text.Id)
            .ExecuteDeleteAsync(cancellationToken);
        await _db.TypingRuns
            .Where(run => run.TypingTextId == text.Id)
            .ExecuteDeleteAsync(cancellationToken);
        DetachDependents([text.Id]);
        _db.TypingTexts.Remove(text);
        await SaveChanges(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RemoveTextsInFolder(Guid folderId, CancellationToken cancellationToken = default)
    {
        var items = await _db.TypingTexts
            .Where(item => item.FolderId == folderId)
            .ToListAsync(cancellationToken);
        if (items.Count == 0)
        {
            return;
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var ids = items.Select(item => item.Id).ToList();
        await _db.TypingAttempts
            .Where(attempt => ids.Contains(attempt.TypingTextId))
            .ExecuteDeleteAsync(cancellationToken);
        await _db.TypingRuns
            .Where(run => ids.Contains(run.TypingTextId))
            .ExecuteDeleteAsync(cancellationToken);
        DetachDependents(ids);
        _db.TypingTexts.RemoveRange(items);
        await SaveChanges(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private void DetachDependents(IReadOnlyCollection<Guid> textIds)
    {
        foreach (var entry in _db.ChangeTracker.Entries<TypingAttempt>()
                     .Where(item => textIds.Contains(item.Entity.TypingTextId))
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }

        foreach (var entry in _db.ChangeTracker.Entries<TypingRun>()
                     .Where(item => textIds.Contains(item.Entity.TypingTextId))
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private sealed record AttemptActivityRow(Guid TypingTextId, DateTimeOffset ActivityAt);

    public async Task RemoveFolder(TypingFolder folder, CancellationToken cancellationToken = default)
    {
        _db.TypingFolders.Remove(folder);
        await SaveChanges(cancellationToken);
    }

    public Task<TypingCatalogConfig?> GetCatalogConfig(CancellationToken cancellationToken = default) =>
        _db.TypingCatalogConfigs.FirstOrDefaultAsync(
            config => config.Id == TypingCatalogConfig.SingletonId,
            cancellationToken);

    public async Task AddCatalogConfig(
        TypingCatalogConfig config,
        CancellationToken cancellationToken = default)
    {
        _db.TypingCatalogConfigs.Add(config);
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
            await ThrowIfCatalogConflict(CancellationToken.None);
            throw;
        }
    }

    private async Task ThrowIfDuplicateFolderName(CancellationToken cancellationToken)
    {
        var pendingFolders = _db.ChangeTracker.Entries<TypingFolder>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToList();
        if (pendingFolders.Count == 0)
        {
            return;
        }

        var existingFolders = await _db.TypingFolders.AsNoTracking().ToListAsync(cancellationToken);
        foreach (var folder in pendingFolders)
        {
            var conflict = existingFolders.FirstOrDefault(existing =>
                existing.Id != folder.Id && existing.Name == folder.Name);
            if (conflict is not null)
            {
                throw new InvalidTypingTextException($"Папка «{folder.Name}» уже существует.");
            }
        }
    }

    private async Task ThrowIfCatalogConflict(CancellationToken cancellationToken)
    {
        var pending = _db.ChangeTracker.Entries<TypingCatalogConfig>()
            .Where(entry => entry.State is EntityState.Added)
            .ToList();
        if (pending.Count == 0)
        {
            return;
        }

        var exists = await _db.TypingCatalogConfigs.AsNoTracking()
            .AnyAsync(config => config.Id == TypingCatalogConfig.SingletonId, cancellationToken);
        if (exists)
        {
            foreach (var entry in pending)
            {
                entry.State = EntityState.Detached;
            }

            throw new InvalidTypingTextException("Каталог текстов уже создан.");
        }
    }
}
