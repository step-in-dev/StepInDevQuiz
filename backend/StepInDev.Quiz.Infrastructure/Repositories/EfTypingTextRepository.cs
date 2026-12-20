using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed class EfTypingTextRepository : ITypingTextRepository
{
    private readonly QuizDbContext _db;
    private readonly IBuiltInTypingTexts _builtIn;

    public EfTypingTextRepository(QuizDbContext db, IBuiltInTypingTexts builtIn)
    {
        _db = db;
        _builtIn = builtIn;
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

    public Task<bool> IsCodeTaken(
        string code,
        Guid? exceptTypingTextId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.TypingTexts.AsNoTracking().Where(item => item.Code == code);
        if (exceptTypingTextId is Guid id)
        {
            query = query.Where(item => item.Id != id);
        }

        return query.AnyAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TypingTextLibraryEntry>> ListLibrary(
        CancellationToken cancellationToken = default)
    {
        var items = await _db.TypingTexts.AsNoTracking().ToListAsync(cancellationToken);
        return items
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
        _db.TypingTexts.Remove(text);
        await SaveChanges(cancellationToken);
    }

    public async Task RemoveTextsInFolder(Guid folderId, CancellationToken cancellationToken = default)
    {
        var items = await _db.TypingTexts
            .Where(item => item.FolderId == folderId)
            .ToListAsync(cancellationToken);

        _db.TypingTexts.RemoveRange(items);
        await SaveChanges(cancellationToken);
    }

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

    public Task<bool> IsCatalogCodeTaken(string code, CancellationToken cancellationToken = default) =>
        _db.TypingCatalogConfigs.AsNoTracking().AnyAsync(config => config.Code == code, cancellationToken);

    public async Task SaveChanges(CancellationToken cancellationToken = default)
    {
        try
        {
            await ThrowIfJoinCodeTaken(cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await ThrowIfDuplicateFolderName(CancellationToken.None);
            await ThrowIfCatalogConflict(CancellationToken.None);
            await ThrowIfJoinCodeTaken(CancellationToken.None);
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
            .Select(entry => entry.Entity)
            .ToList();
        if (pending.Count == 0)
        {
            return;
        }

        var exists = await _db.TypingCatalogConfigs.AsNoTracking()
            .AnyAsync(config => config.Id == TypingCatalogConfig.SingletonId, cancellationToken);
        if (exists)
        {
            throw new InvalidTypingTextException("Свободный тренажёр уже создан.");
        }
    }

    private async Task ThrowIfJoinCodeTaken(CancellationToken cancellationToken)
    {
        foreach (var text in PendingTexts())
        {
            if (await IsJoinCodeTaken(text.Code, text.Id, catalogId: null, cancellationToken))
            {
                throw new InvalidTypingTextException($"Код «{text.Code}» уже занят.");
            }
        }

        foreach (var config in PendingCatalogs())
        {
            if (await IsJoinCodeTaken(config.Code, exceptTextId: null, config.Id, cancellationToken))
            {
                throw new InvalidTypingTextException($"Код «{config.Code}» уже занят.");
            }
        }
    }

    private List<TypingText> PendingTexts() =>
        _db.ChangeTracker.Entries<TypingText>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToList();

    private List<TypingCatalogConfig> PendingCatalogs() =>
        _db.ChangeTracker.Entries<TypingCatalogConfig>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToList();

    private async Task<bool> IsJoinCodeTaken(
        string code,
        Guid? exceptTextId,
        int? catalogId,
        CancellationToken cancellationToken)
    {
        if (_builtIn.IsCodeTaken(code))
        {
            return true;
        }

        var textTaken = await _db.TypingTexts.AsNoTracking()
            .AnyAsync(item => item.Code == code && (exceptTextId == null || item.Id != exceptTextId), cancellationToken);
        var catalogTaken = await _db.TypingCatalogConfigs.AsNoTracking()
            .AnyAsync(item => item.Code == code && (catalogId == null || item.Id != catalogId), cancellationToken);
        var quizTaken = await _db.Quizzes.AsNoTracking().AnyAsync(quiz => quiz.Code == code, cancellationToken);
        var crosswordTaken = await _db.Crosswords.AsNoTracking()
            .AnyAsync(crossword => crossword.Code == code, cancellationToken);
        return textTaken || catalogTaken || quizTaken || crosswordTaken;
    }
}
