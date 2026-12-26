using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed partial class EfTypingRunRepository
{
    public async Task<int> MoveAttemptsToRun(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken = default)
    {
        var distinctIds = AttemptIdList.NormalizeOrThrow(attemptIds);
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var target = await _db.TypingRuns
            .AsNoTracking()
            .Where(run => run.Id == targetRunId)
            .Select(run => new RunRefRow(run.Id, run.TypingTextId))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new QuizAttemptInvalidException(RunNotFoundMessage);
        var found = await LoadAttemptRefsAsync(distinctIds, cancellationToken);
        EnsureAllFound(found, distinctIds);
        if (found.Any(attempt => attempt.TypingTextId != target.TypingTextId))
        {
            throw new QuizAttemptInvalidException(
                "Попытку можно перенести только в группу этого же текста.");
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

        var updated = await _db.TypingAttempts
            .Where(item => toMove.Contains(item.Id))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RunId, targetRunId),
                cancellationToken);
        DetachTrackedAttempts(toMove);

        await transaction.CommitAsync(cancellationToken);
        return updated;
    }

    public async Task<(TypingRun NewRun, int MovedCount, int SubmittedCount, DateTimeOffset? LatestActivityAt)>
        MoveAttemptsToNewRun(
            IReadOnlyList<Guid> attemptIds,
            string? name,
            CancellationToken cancellationToken = default)
    {
        var distinctIds = AttemptIdList.NormalizeOrThrow(attemptIds);
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var found = await _db.TypingAttempts
            .AsNoTracking()
            .Where(attempt => distinctIds.Contains(attempt.Id))
            .Select(attempt => new AttemptStatsRow(
                attempt.Id, attempt.TypingTextId, attempt.Status, attempt.OpenedAt, attempt.SubmittedAt))
            .ToListAsync(cancellationToken);
        if (found.Count != distinctIds.Count)
        {
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        }

        var typingTextId = found[0].TypingTextId;
        if (found.Any(attempt => attempt.TypingTextId != typingTextId))
        {
            throw new QuizAttemptInvalidException(
                "Попытку можно перенести только в группу этого же текста.");
        }

        var hasActive = await _db.TypingRuns
            .AsNoTracking()
            .AnyAsync(run => run.TypingTextId == typingTextId && run.IsActive, cancellationToken);
        var createdAt = found.Min(attempt => attempt.OpenedAt);
        var result = await CreateRunAndAssignAttemptsAsync(
            typingTextId, name, createdAt, isActive: !hasActive, found, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private async Task<(TypingRun NewRun, int MovedCount, int SubmittedCount, DateTimeOffset? LatestActivityAt)>
        CreateRunAndAssignAttemptsAsync(
            Guid typingTextId,
            string? name,
            DateTimeOffset createdAt,
            bool isActive,
            IReadOnlyList<AttemptStatsRow> candidates,
            CancellationToken cancellationToken)
    {
        var newRun = TypingRun.Create(typingTextId, name, createdAt, isActive);
        _db.TypingRuns.Add(newRun);
        await _db.SaveChangesAsync(cancellationToken);

        var ids = candidates.Select(item => item.Id).ToList();
        var moved = await _db.TypingAttempts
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
        await _db.TypingAttempts
            .AsNoTracking()
            .Where(item => distinctIds.Contains(item.Id))
            .Select(item => new AttemptRefRow(item.Id, item.TypingTextId, item.RunId))
            .ToListAsync(cancellationToken);

    private static void EnsureAllFound(IReadOnlyList<AttemptRefRow> found, List<Guid> distinctIds)
    {
        if (found.Count != distinctIds.Count)
        {
            throw new QuizAttemptInvalidException(AttemptIdList.AttemptNotFoundMessage);
        }
    }

    private sealed record RunRefRow(Guid Id, Guid TypingTextId);

    private sealed record AttemptRefRow(Guid Id, Guid TypingTextId, Guid RunId);

    private sealed record AttemptStatsRow(
        Guid Id,
        Guid TypingTextId,
        QuizAttemptStatus Status,
        DateTimeOffset OpenedAt,
        DateTimeOffset? SubmittedAt);
}
