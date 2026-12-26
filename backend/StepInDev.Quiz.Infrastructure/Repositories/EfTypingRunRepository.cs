using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed partial class EfTypingRunRepository : ITypingRunRepository
{
    private const string RunNotFoundMessage = "Группа не найдена.";
    private readonly QuizDbContext _db;

    public EfTypingRunRepository(QuizDbContext db)
    {
        _db = db;
    }

    public Task<TypingRun?> GetById(Guid runId, CancellationToken cancellationToken = default) =>
        _db.TypingRuns.FirstOrDefaultAsync(run => run.Id == runId, cancellationToken);

    public Task<TypingRun?> GetActiveRun(Guid typingTextId, CancellationToken cancellationToken = default) =>
        _db.TypingRuns.FirstOrDefaultAsync(
            run => run.TypingTextId == typingTextId && run.IsActive,
            cancellationToken);

    public async Task<TypingRun> EnsureActiveRun(
        Guid typingTextId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (typingTextId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор текста.", nameof(typingTextId));
        }

        var active = await _db.TypingRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.TypingTextId == typingTextId && item.IsActive,
                cancellationToken);
        if (active is not null)
        {
            return active;
        }

        var run = TypingRun.Create(typingTextId, name: null, now, isActive: true);
        _db.TypingRuns.Add(run);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return run;
        }
        catch (DbUpdateException)
        {
            _db.Entry(run).State = EntityState.Detached;
            var winner = await _db.TypingRuns
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.TypingTextId == typingTextId && item.IsActive,
                    CancellationToken.None);
            if (winner is not null)
            {
                return winner;
            }

            throw;
        }
    }

    public async Task<TypingRun> StartNewRun(
        Guid typingTextId,
        string? name,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (typingTextId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор текста.", nameof(typingTextId));
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        await _db.TypingRuns
            .Where(run => run.TypingTextId == typingTextId && run.IsActive)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(run => run.IsActive, false),
                cancellationToken);
        DetachTrackedRuns(typingTextId);

        var run = TypingRun.Create(typingTextId, name, now, isActive: true);
        _db.TypingRuns.Add(run);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return run;
    }

    public async Task<bool> DeleteRun(Guid runId, CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var meta = await _db.TypingRuns
            .AsNoTracking()
            .Where(run => run.Id == runId)
            .Select(run => new RunMetaRow(run.Id, run.TypingTextId, run.IsActive))
            .FirstOrDefaultAsync(cancellationToken);
        if (meta is null)
        {
            return false;
        }

        // Delete attempts explicitly: FK cascade only applies when foreign_keys=ON.
        await _db.TypingAttempts
            .Where(attempt => attempt.RunId == runId)
            .ExecuteDeleteAsync(cancellationToken);
        await _db.TypingRuns
            .Where(run => run.Id == runId)
            .ExecuteDeleteAsync(cancellationToken);
        DetachTrackedAttemptsByRun(runId);
        DetachTrackedRun(runId);
        if (meta.IsActive)
        {
            await PromoteLatestRunAsync(meta.TypingTextId, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> SetActiveRun(Guid runId, CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var meta = await _db.TypingRuns
            .AsNoTracking()
            .Where(run => run.Id == runId)
            .Select(run => new RunMetaRow(run.Id, run.TypingTextId, run.IsActive))
            .FirstOrDefaultAsync(cancellationToken);
        if (meta is null)
        {
            return false;
        }

        if (!meta.IsActive)
        {
            await _db.TypingRuns
                .Where(run => run.TypingTextId == meta.TypingTextId && run.IsActive)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(run => run.IsActive, false),
                    cancellationToken);
            var activated = await _db.TypingRuns
                .Where(run => run.Id == runId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(run => run.IsActive, true),
                    cancellationToken);
            if (activated != 1)
            {
                return false;
            }

            DetachTrackedRuns(meta.TypingTextId);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<TypingRunListRow>> ListRunSummaries(
        Guid typingTextId,
        CancellationToken cancellationToken = default)
    {
        var runs = await _db.TypingRuns
            .AsNoTracking()
            .Where(run => run.TypingTextId == typingTextId)
            .ToListAsync(cancellationToken);
        var attempts = await _db.TypingAttempts
            .AsNoTracking()
            .Where(attempt => attempt.TypingTextId == typingTextId)
            .Select(attempt => new AttemptRunRow(
                attempt.RunId, attempt.Status, attempt.OpenedAt, attempt.SubmittedAt))
            .ToListAsync(cancellationToken);

        var byRun = attempts
            .GroupBy(attempt => attempt.RunId)
            .ToDictionary(
                group => group.Key,
                group => (
                    Count: group.Count(),
                    Submitted: group.Count(item => item.Status == QuizAttemptStatus.Submitted),
                    Latest: group.Max(item => item.SubmittedAt ?? item.OpenedAt)));

        return runs
            .Select(run => byRun.TryGetValue(run.Id, out var stats)
                ? new TypingRunListRow(
                    run.Id, run.TypingTextId, run.Name, run.CreatedAt, run.IsActive,
                    stats.Count, stats.Submitted, stats.Latest)
                : new TypingRunListRow(
                    run.Id, run.TypingTextId, run.Name, run.CreatedAt, run.IsActive,
                    0, 0, null))
            .ToList();
    }

    public Task SaveChanges(CancellationToken cancellationToken = default) =>
        _db.SaveChangesAsync(cancellationToken);

    private async Task PromoteLatestRunAsync(Guid typingTextId, CancellationToken cancellationToken)
    {
        var remaining = await _db.TypingRuns
            .AsNoTracking()
            .Where(run => run.TypingTextId == typingTextId)
            .Select(run => new RunCreatedRow(run.Id, run.CreatedAt))
            .ToListAsync(cancellationToken);
        if (remaining.Count == 0)
        {
            return;
        }

        var next = remaining
            .OrderByDescending(run => run.CreatedAt)
            .ThenBy(run => run.Id)
            .First();
        DetachTrackedRun(next.Id);
        await _db.TypingRuns
            .Where(run => run.Id == next.Id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(run => run.IsActive, true),
                cancellationToken);
    }

    private void DetachTrackedRuns(Guid typingTextId)
    {
        foreach (var entry in _db.ChangeTracker.Entries<TypingRun>()
                     .Where(item => item.Entity.TypingTextId == typingTextId)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private void DetachTrackedRun(Guid runId)
    {
        var tracked = _db.TypingRuns.Local.FirstOrDefault(run => run.Id == runId);
        if (tracked is not null)
        {
            _db.Entry(tracked).State = EntityState.Detached;
        }
    }

    private void DetachTrackedAttempts(IEnumerable<Guid> attemptIds)
    {
        var idSet = attemptIds as HashSet<Guid> ?? new HashSet<Guid>(attemptIds);
        foreach (var entry in _db.ChangeTracker.Entries<TypingAttempt>()
                     .Where(item => idSet.Contains(item.Entity.Id))
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private void DetachTrackedAttemptsByRun(Guid runId)
    {
        foreach (var entry in _db.ChangeTracker.Entries<TypingAttempt>()
                     .Where(item => item.Entity.RunId == runId)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private sealed record RunMetaRow(Guid Id, Guid TypingTextId, bool IsActive);

    private sealed record RunCreatedRow(Guid Id, DateTimeOffset CreatedAt);

    private sealed record AttemptRunRow(
        Guid RunId, QuizAttemptStatus Status, DateTimeOffset OpenedAt, DateTimeOffset? SubmittedAt);
}
