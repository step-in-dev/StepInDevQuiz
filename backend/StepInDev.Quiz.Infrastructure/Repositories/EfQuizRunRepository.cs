using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed partial class EfQuizRunRepository : IQuizRunRepository
{
    private const string RunNotFoundMessage = "Группа не найдена.";
    private readonly QuizDbContext _db;

    public EfQuizRunRepository(QuizDbContext db)
    {
        _db = db;
    }

    public Task<QuizRun?> GetById(Guid runId, CancellationToken cancellationToken = default) =>
        _db.QuizRuns.FirstOrDefaultAsync(run => run.Id == runId, cancellationToken);

    public Task<QuizRun?> GetActiveRun(Guid quizId, CancellationToken cancellationToken = default) =>
        _db.QuizRuns.FirstOrDefaultAsync(
            run => run.QuizId == quizId && run.IsActive,
            cancellationToken);

    public async Task<QuizRun> EnsureActiveRun(
        Guid quizId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (quizId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор теста.", nameof(quizId));
        }

        var active = await _db.QuizRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.QuizId == quizId && item.IsActive, cancellationToken);
        if (active is not null)
        {
            return active;
        }

        var run = QuizRun.Create(quizId, name: null, now, isActive: true);
        _db.QuizRuns.Add(run);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return run;
        }
        catch (DbUpdateException)
        {
            _db.Entry(run).State = EntityState.Detached;
            var winner = await _db.QuizRuns
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.QuizId == quizId && item.IsActive,
                    CancellationToken.None);
            if (winner is not null)
            {
                return winner;
            }

            throw;
        }
    }

    public async Task<QuizRun> StartNewRun(
        Guid quizId,
        string? name,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (quizId == Guid.Empty)
        {
            throw new ArgumentException("Нужен идентификатор теста.", nameof(quizId));
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        await _db.QuizRuns
            .Where(run => run.QuizId == quizId && run.IsActive)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(run => run.IsActive, false),
                cancellationToken);
        DetachTrackedRuns(quizId);

        var run = QuizRun.Create(quizId, name, now, isActive: true);
        _db.QuizRuns.Add(run);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return run;
    }

    public async Task<bool> DeleteRun(Guid runId, CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var meta = await _db.QuizRuns
            .AsNoTracking()
            .Where(run => run.Id == runId)
            .Select(run => new RunMetaRow(run.Id, run.QuizId, run.IsActive))
            .FirstOrDefaultAsync(cancellationToken);
        if (meta is null)
        {
            return false;
        }
        // Delete attempts explicitly: FK cascade only applies when foreign_keys=ON.
        await _db.QuizAttempts
            .Where(attempt => attempt.RunId == runId)
            .ExecuteDeleteAsync(cancellationToken);
        await _db.QuizRuns
            .Where(run => run.Id == runId)
            .ExecuteDeleteAsync(cancellationToken);
        DetachTrackedAttemptsByRun(runId);
        DetachTrackedRun(runId);
        if (meta.IsActive)
        {
            await PromoteLatestRunAsync(meta.QuizId, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> SetActiveRun(Guid runId, CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var meta = await _db.QuizRuns
            .AsNoTracking()
            .Where(run => run.Id == runId)
            .Select(run => new RunMetaRow(run.Id, run.QuizId, run.IsActive))
            .FirstOrDefaultAsync(cancellationToken);
        if (meta is null)
        {
            return false;
        }

        if (!meta.IsActive)
        {
            await _db.QuizRuns
                .Where(run => run.QuizId == meta.QuizId && run.IsActive)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(run => run.IsActive, false),
                    cancellationToken);
            var activated = await _db.QuizRuns
                .Where(run => run.Id == runId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(run => run.IsActive, true),
                    cancellationToken);
            if (activated != 1)
            {
                // Run vanished between the read and the update: disposing the
                // transaction without committing restores the previous active run.
                return false;
            }

            DetachTrackedRuns(meta.QuizId);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<QuizRunListRow>> ListRunSummaries(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        var runs = await _db.QuizRuns
            .AsNoTracking()
            .Where(run => run.QuizId == quizId)
            .ToListAsync(cancellationToken);
        var attempts = await _db.QuizAttempts
            .AsNoTracking()
            .Where(attempt => attempt.QuizId == quizId)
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
                ? new QuizRunListRow(
                    run.Id, run.QuizId, run.Name, run.CreatedAt, run.IsActive,
                    stats.Count, stats.Submitted, stats.Latest)
                : new QuizRunListRow(
                    run.Id, run.QuizId, run.Name, run.CreatedAt, run.IsActive,
                    0, 0, null))
            .ToList();
    }

    public Task SaveChanges(CancellationToken cancellationToken = default) =>
        _db.SaveChangesAsync(cancellationToken);

    private async Task PromoteLatestRunAsync(Guid quizId, CancellationToken cancellationToken)
    {
        var remaining = await _db.QuizRuns
            .AsNoTracking()
            .Where(run => run.QuizId == quizId)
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
        await _db.QuizRuns
            .Where(run => run.Id == next.Id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(run => run.IsActive, true),
                cancellationToken);
    }

    private void DetachTrackedRuns(Guid quizId)
    {
        foreach (var entry in _db.ChangeTracker.Entries<QuizRun>()
                     .Where(item => item.Entity.QuizId == quizId)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private void DetachTrackedRun(Guid runId)
    {
        var tracked = _db.QuizRuns.Local.FirstOrDefault(run => run.Id == runId);
        if (tracked is not null)
        {
            _db.Entry(tracked).State = EntityState.Detached;
        }
    }

    private void DetachTrackedAttempts(IEnumerable<Guid> attemptIds)
    {
        var idSet = attemptIds as HashSet<Guid> ?? new HashSet<Guid>(attemptIds);
        foreach (var entry in _db.ChangeTracker.Entries<QuizAttempt>()
                     .Where(item => idSet.Contains(item.Entity.Id))
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private void DetachTrackedAttemptsByRun(Guid runId)
    {
        foreach (var entry in _db.ChangeTracker.Entries<QuizAttempt>()
                     .Where(item => item.Entity.RunId == runId)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private sealed record RunMetaRow(Guid Id, Guid QuizId, bool IsActive);

    private sealed record RunCreatedRow(Guid Id, DateTimeOffset CreatedAt);

    private sealed record AttemptRunRow(
        Guid RunId, QuizAttemptStatus Status, DateTimeOffset OpenedAt, DateTimeOffset? SubmittedAt);
}
