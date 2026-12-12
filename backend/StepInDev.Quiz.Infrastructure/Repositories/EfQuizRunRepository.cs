using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed class EfQuizRunRepository : IQuizRunRepository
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

        var active = await GetActiveRun(quizId, cancellationToken);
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

    public async Task MoveAttemptToRun(
        Guid attemptId,
        Guid targetRunId,
        CancellationToken cancellationToken = default)
    {
        var attempt = await _db.QuizAttempts
            .AsNoTracking()
            .Where(item => item.Id == attemptId)
            .Select(item => new AttemptRefRow(item.Id, item.QuizId, item.RunId))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new QuizAttemptInvalidException("Попытка не найдена.");
        var target = await _db.QuizRuns
            .AsNoTracking()
            .Where(run => run.Id == targetRunId)
            .Select(run => new RunRefRow(run.Id, run.QuizId))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new QuizAttemptInvalidException(RunNotFoundMessage);
        if (attempt.QuizId != target.QuizId)
        {
            throw new QuizAttemptInvalidException(
                "Попытку можно перенести только в группу этого же теста.");
        }

        if (attempt.RunId == targetRunId)
        {
            return;
        }

        await _db.QuizAttempts
            .Where(item => item.Id == attemptId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RunId, targetRunId),
                cancellationToken);
        DetachTrackedAttempt(attemptId);
    }

    public async Task<(QuizRun NewRun, int MovedCount, int SubmittedCount, DateTimeOffset? LatestActivityAt)>
        SplitAttemptsToNewRun(
            Guid pivotAttemptId,
            string? name,
            CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var pivot = await _db.QuizAttempts
            .AsNoTracking()
            .Where(item => item.Id == pivotAttemptId)
            .Select(item => new PivotRow(item.Id, item.QuizId, item.RunId, item.OpenedAt))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new QuizAttemptInvalidException("Попытка не найдена.");
        if (pivot.RunId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException("У попытки нет группы.");
        }

        var sourceRun = await _db.QuizRuns
            .AsNoTracking()
            .Where(run => run.Id == pivot.RunId)
            .Select(run => new RunMetaRow(run.Id, run.QuizId, run.IsActive))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new QuizAttemptInvalidException(RunNotFoundMessage);
        if (sourceRun.QuizId != pivot.QuizId)
        {
            throw new QuizAttemptInvalidException(RunNotFoundMessage);
        }

        // SQLite cannot translate DateTimeOffset comparisons: fetch the run's
        // attempts by translatable keys and filter by OpenedAt in memory.
        var candidates = (await _db.QuizAttempts
            .AsNoTracking()
            .Where(item => item.QuizId == pivot.QuizId && item.RunId == pivot.RunId)
            .Select(item => new SplitCandidateRow(item.Id, item.Status, item.OpenedAt, item.SubmittedAt))
            .ToListAsync(cancellationToken))
            .Where(item => item.OpenedAt >= pivot.OpenedAt)
            .ToList();
        if (candidates.Count == 0)
        {
            throw new QuizAttemptInvalidException("Попытка не найдена.");
        }

        if (sourceRun.IsActive)
        {
            await _db.QuizRuns
                .Where(run => run.Id == sourceRun.Id)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(run => run.IsActive, false),
                    cancellationToken);
        }

        DetachTrackedRun(sourceRun.Id);
        var newRun = QuizRun.Create(
            pivot.QuizId,
            name,
            pivot.OpenedAt,
            isActive: sourceRun.IsActive);
        _db.QuizRuns.Add(newRun);
        await _db.SaveChangesAsync(cancellationToken);

        var ids = candidates.Select(item => item.Id).ToList();
        var moved = await _db.QuizAttempts
            .Where(item => ids.Contains(item.Id))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RunId, newRun.Id),
                cancellationToken);
        foreach (var id in ids)
        {
            DetachTrackedAttempt(id);
        }

        await transaction.CommitAsync(cancellationToken);
        var submitted = candidates.Count(item => item.Status == QuizAttemptStatus.Submitted);
        var latest = candidates.Max(item => item.SubmittedAt ?? item.OpenedAt);
        return (newRun, moved, submitted, latest);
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

    private void DetachTrackedAttempt(Guid attemptId)
    {
        var tracked = _db.QuizAttempts.Local.FirstOrDefault(item => item.Id == attemptId);
        if (tracked is not null)
        {
            _db.Entry(tracked).State = EntityState.Detached;
        }
    }

    private sealed record RunMetaRow(Guid Id, Guid QuizId, bool IsActive);

    private sealed record RunRefRow(Guid Id, Guid QuizId);

    private sealed record RunCreatedRow(Guid Id, DateTimeOffset CreatedAt);

    private sealed record AttemptRefRow(Guid Id, Guid QuizId, Guid RunId);

    private sealed record PivotRow(Guid Id, Guid QuizId, Guid RunId, DateTimeOffset OpenedAt);

    private sealed record SplitCandidateRow(
        Guid Id, QuizAttemptStatus Status, DateTimeOffset OpenedAt, DateTimeOffset? SubmittedAt);

    private sealed record AttemptRunRow(
        Guid RunId, QuizAttemptStatus Status, DateTimeOffset OpenedAt, DateTimeOffset? SubmittedAt);
}
