using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed partial class EfQuizRunRepository
{
    public async Task<int> MoveAttemptsToRun(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken = default)
    {
        var distinctIds = AttemptIdList.NormalizeOrThrow(attemptIds);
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

        var updated = await _db.QuizAttempts
            .Where(item => toMove.Contains(item.Id))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RunId, targetRunId),
                cancellationToken);
        DetachTrackedAttempts(toMove);

        await transaction.CommitAsync(cancellationToken);
        return updated;
    }

    public async Task<(QuizRun NewRun, int MovedCount, int SubmittedCount, DateTimeOffset? LatestActivityAt)>
        MoveAttemptsToNewRun(
            IReadOnlyList<Guid> attemptIds,
            string? name,
            CancellationToken cancellationToken = default)
    {
        var distinctIds = AttemptIdList.NormalizeOrThrow(attemptIds);
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var found = await _db.QuizAttempts
            .AsNoTracking()
            .Where(attempt => distinctIds.Contains(attempt.Id))
            .Select(attempt => new AttemptStatsRow(
                attempt.Id, attempt.QuizId, attempt.Status, attempt.OpenedAt, attempt.SubmittedAt))
            .ToListAsync(cancellationToken);
        if (found.Count != distinctIds.Count)
        {
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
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
        var result = await CreateRunAndAssignAttemptsAsync(
            quizId, name, createdAt, isActive: !hasActive, found, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private async Task<(QuizRun NewRun, int MovedCount, int SubmittedCount, DateTimeOffset? LatestActivityAt)>
        CreateRunAndAssignAttemptsAsync(
            Guid quizId,
            string? name,
            DateTimeOffset createdAt,
            bool isActive,
            IReadOnlyList<AttemptStatsRow> candidates,
            CancellationToken cancellationToken)
    {
        var newRun = QuizRun.Create(quizId, name, createdAt, isActive);
        _db.QuizRuns.Add(newRun);
        await _db.SaveChangesAsync(cancellationToken);

        var ids = candidates.Select(item => item.Id).ToList();
        var moved = await _db.QuizAttempts
            .Where(item => ids.Contains(item.Id))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RunId, newRun.Id),
                cancellationToken);
        DetachTrackedAttempts(ids);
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
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        }
    }

    private sealed record RunRefRow(Guid Id, Guid QuizId);

    private sealed record AttemptRefRow(Guid Id, Guid QuizId, Guid RunId);

    private sealed record AttemptStatsRow(
        Guid Id,
        Guid QuizId,
        QuizAttemptStatus Status,
        DateTimeOffset OpenedAt,
        DateTimeOffset? SubmittedAt);
}
