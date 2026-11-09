using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed class EfMarkScaleRepository : IMarkScaleRepository
{
    private readonly QuizDbContext _db;

    public EfMarkScaleRepository(QuizDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<MarkScale>> List(CancellationToken cancellationToken = default)
    {
        return await _db.MarkScales.ToListAsync(cancellationToken);
    }

    public Task<MarkScale?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        return _db.MarkScales.FirstOrDefaultAsync(scale => scale.Id == id, cancellationToken);
    }

    public Task<bool> Exists(Guid id, CancellationToken cancellationToken = default)
    {
        return _db.MarkScales.AsNoTracking().AnyAsync(scale => scale.Id == id, cancellationToken);
    }

    public async Task<Guid?> GetDefaultId(CancellationToken cancellationToken = default)
    {
        var id = await _db.MarkScales
            .AsNoTracking()
            .Where(scale => scale.IsDefaultForNewQuizzes)
            .Select(scale => (Guid?)scale.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return id;
    }

    public async Task<MarkScale?> FindByName(string name, CancellationToken cancellationToken = default)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return null;
        }

        var key = MarkScale.NormalizeNameKey(trimmed);
        return await _db.MarkScales.FirstOrDefaultAsync(
            scale => scale.NameNormalized == key,
            cancellationToken);
    }

    public Task Add(MarkScale scale, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scale);
        _db.MarkScales.Add(scale);
        return Task.CompletedTask;
    }

    public Task Remove(MarkScale scale, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scale);
        _db.MarkScales.Remove(scale);
        return Task.CompletedTask;
    }

    public Task<int> CountQuizzesUsing(Guid markScaleId, CancellationToken cancellationToken = default)
    {
        return _db.Quizzes.AsNoTracking().CountAsync(
            quiz => quiz.MarkScaleId == markScaleId,
            cancellationToken);
    }

    public async Task SaveChanges(CancellationToken cancellationToken = default)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Duplicate-key race on unique NameNormalized: existence check → app conflict.
            var pending = _db.ChangeTracker.Entries<MarkScale>()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
                .Select(entry => entry.Entity)
                .ToList();

            var existingScales = await _db.MarkScales
                .AsNoTracking()
                .ToListAsync(CancellationToken.None);

            foreach (var scale in pending)
            {
                var conflict = existingScales.FirstOrDefault(existing =>
                    existing.Id != scale.Id && existing.NameNormalized == scale.NameNormalized);
                if (conflict is not null)
                {
                    throw new InvalidQuizException($"Шкала «{conflict.Name}» уже существует.");
                }
            }

            throw;
        }
    }

    public async Task InTransaction(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await action(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
