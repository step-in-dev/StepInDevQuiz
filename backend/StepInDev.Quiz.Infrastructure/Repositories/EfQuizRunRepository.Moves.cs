using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed partial class EfQuizRunRepository
{
    private const string AttemptNotFoundMessage = "Попытка не найдена.";

    public Task MoveAttemptToRun(
        Guid attemptId,
        Guid targetRunId,
        CancellationToken cancellationToken = default) =>
        MoveAttemptsToRun([attemptId], targetRunId, cancellationToken);

    public async Task<int> MoveAttemptsToRun(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken = default)
    {
        var distinctIds = DistinctIdsOrThrow(attemptIds);
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var target = await _db.QuizRuns
            .AsNoTracking()
            .Where(run => run.Id == targetRunId)
            .Select(run => new RunRefRow(run.Id, run.QuizId))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new QuizAttemptInvalidException(RunNotFoundMessage);
        var found = await LoadAttemptRefsAsync(distinctIds, cancellationToken);
        EnsureAllFound(found, distinctIds);
        if (found.Any(attempt => attempt.QuizId != target.QuizId))
        {
            throw new QuizAttemptInvalidException(
                "Попытку можно перенести только в группу этого же теста.");
        }

        var toMove = found
            .Where(attempt => attempt.RunId != targetRunId)
            .Select(attempt => attempt.Id)
            .ToList();
        if (toMove.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return 0;
        }

        await _db.QuizAttempts
            .Where(item => toMove.Contains(item.Id))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RunId, targetRunId),
                cancellationToken);
        foreach (var id in toMove)
        {
            DetachTrackedAttempt(id);
        }

        await transaction.CommitAsync(cancellationToken);
        return toMove.Count;
    }

    public async Task<(QuizRun NewRun, int MovedCount, int SubmittedCount, DateTimeOffset? LatestActivityAt)>
        MoveAttemptsToNewRun(
            IReadOnlyList<Guid> attemptIds,
            string? name,
            DateTimeOffset now,
            CancellationToken cancellationToken = default)
    {
        var distinctIds = DistinctIdsOrThrow(attemptIds);
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var found = await _db.QuizAttempts
            .AsNoTracking()
            .Where(attempt => distinctIds.Contains(attempt.Id))
            .Select(attempt => new MoveCandidateRow(
                attempt.Id, attempt.QuizId, attempt.Status, attempt.OpenedAt, attempt.SubmittedAt))
            .ToListAsync(cancellationToken);
        if (found.Count != distinctIds.Count)
        {
            throw new QuizAttemptInvalidException(AttemptNotFoundMessage);
        }

        var quizId = found[0].QuizId;
        if (found.Any(attempt => attempt.QuizId != quizId))
        {
            throw new QuizAttemptInvalidException(
                "Попытку можно перенести только в группу этого же теста.");
        }

        var hasActive = await _db.QuizRuns
            .AsNoTracking()
            .AnyAsync(run => run.QuizId == quizId && run.IsActive, cancellationToken);
        var createdAt = found.Min(attempt => attempt.OpenedAt);
        var newRun = QuizRun.Create(quizId, name, createdAt, isActive: !hasActive);
        _db.QuizRuns.Add(newRun);
        await _db.SaveChangesAsync(cancellationToken);
        await _db.QuizAttempts
            .Where(item => distinctIds.Contains(item.Id))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RunId, newRun.Id),
                cancellationToken);
        foreach (var id in distinctIds)
        {
            DetachTrackedAttempt(id);
        }

        await transaction.CommitAsync(cancellationToken);
        var submitted = found.Count(attempt => attempt.Status == QuizAttemptStatus.Submitted);
        var latest = found.Max(attempt => attempt.SubmittedAt ?? attempt.OpenedAt);
        return (newRun, distinctIds.Count, submitted, latest);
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
            ?? throw new QuizAttemptInvalidException(AttemptNotFoundMessage);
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
            throw new QuizAttemptInvalidException(AttemptNotFoundMessage);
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

    private async Task<List<AttemptRefRow>> LoadAttemptRefsAsync(
        IReadOnlyList<Guid> distinctIds,
        CancellationToken cancellationToken) =>
        await _db.QuizAttempts
            .AsNoTracking()
            .Where(item => distinctIds.Contains(item.Id))
            .Select(item => new AttemptRefRow(item.Id, item.QuizId, item.RunId))
            .ToListAsync(cancellationToken);

    private static void EnsureAllFound(IReadOnlyList<AttemptRefRow> found, List<Guid> distinctIds)
    {
        if (found.Count != distinctIds.Count)
        {
            throw new QuizAttemptInvalidException(AttemptNotFoundMessage);
        }
    }

    private static List<Guid> DistinctIdsOrThrow(IReadOnlyList<Guid> attemptIds)
    {
        ArgumentNullException.ThrowIfNull(attemptIds);
        if (attemptIds.Count == 0 || attemptIds.Contains(Guid.Empty))
        {
            throw new QuizAttemptInvalidException(AttemptNotFoundMessage);
        }

        return attemptIds.Distinct().ToList();
    }

    private sealed record RunRefRow(Guid Id, Guid QuizId);

    private sealed record AttemptRefRow(Guid Id, Guid QuizId, Guid RunId);

    private sealed record PivotRow(Guid Id, Guid QuizId, Guid RunId, DateTimeOffset OpenedAt);

    private sealed record SplitCandidateRow(
        Guid Id, QuizAttemptStatus Status, DateTimeOffset OpenedAt, DateTimeOffset? SubmittedAt);

    private sealed record MoveCandidateRow(
        Guid Id,
        Guid QuizId,
        QuizAttemptStatus Status,
        DateTimeOffset OpenedAt,
        DateTimeOffset? SubmittedAt);
}
