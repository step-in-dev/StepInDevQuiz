using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed class EfQuizAttemptRepository : IQuizAttemptRepository
{
    private readonly QuizDbContext _db;

    public EfQuizAttemptRepository(QuizDbContext db)
    {
        _db = db;
    }

    public async Task Add(QuizAttempt attempt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        if (attempt.RunId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException("Попытка не связана с группой.");
        }
        try
        {
            await _db.QuizAttempts.AddAsync(attempt, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            // Concurrent recreate-on-submit for the same attempt id: the winner already
            // persisted the row, so the loser should look like a duplicate submit.
            var exists = await _db.QuizAttempts
                .AsNoTracking()
                .AnyAsync(row => row.Id == attempt.Id, CancellationToken.None);
            if (exists)
            {
                throw new QuizAttemptConflictException("Попытка уже отправлена.", ex);
            }

            throw;
        }
    }

    public Task<QuizAttempt?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        return _db.QuizAttempts.FirstOrDefaultAsync(attempt => attempt.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<QuizAttemptListRow>> ListByQuizId(
        Guid quizId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        // Project without answer/grade/snapshot JSON so the teacher poll stays cheap.
        // SQLite cannot ORDER BY DateTimeOffset in SQL; sort after materialization.
        var query = _db.QuizAttempts
            .AsNoTracking()
            .Where(attempt => attempt.QuizId == quizId);
        if (runId is Guid run)
        {
            query = query.Where(attempt => attempt.RunId == run);
        }

        var rows = await query
            .Select(attempt => new QuizAttemptListRow(
                attempt.Id,
                attempt.FullName,
                attempt.Status,
                attempt.OpenedAt,
                attempt.SubmittedAt,
                attempt.Correct,
                attempt.Total,
                attempt.FocusLossCount,
                attempt.ClientIpAddress,
                attempt.ProgressUpdatedAt,
                attempt.CurrentQuestion,
                attempt.QuestionCount,
                attempt.RunId,
                attempt.ClientHostName))
            .ToListAsync(cancellationToken);
        return rows
            .OrderByDescending(attempt => attempt.OpenedAt)
            .ToList();
    }

    public async Task<IReadOnlyList<QuizAttemptSnapshotRow>> ListSubmittedDetailsByQuizId(
        Guid quizId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.QuizAttempts
            .AsNoTracking()
            .Where(attempt =>
                attempt.QuizId == quizId
                && attempt.Status == QuizAttemptStatus.Submitted
                && attempt.SubmittedAt != null);
        if (runId is Guid run)
        {
            query = query.Where(attempt => attempt.RunId == run);
        }

        var rows = await query
            .Select(attempt => new QuizAttemptSnapshotRow(
                attempt.Id,
                attempt.SubmittedAt!.Value,
                attempt.AnswersJson,
                attempt.GradeJson,
                attempt.QuizSnapshotJson))
            .ToListAsync(cancellationToken);
        return rows
            .OrderByDescending(attempt => attempt.SubmittedAt)
            .ToList();
    }

    public async Task<IReadOnlyList<QuizAttempt>> ListSubmittedByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        var attempts = await _db.QuizAttempts
            .Where(attempt =>
                attempt.QuizId == quizId
                && attempt.Status == QuizAttemptStatus.Submitted)
            .ToListAsync(cancellationToken);
        return attempts
            .OrderByDescending(attempt => attempt.SubmittedAt)
            .ToList();
    }

    public async Task<bool> DeleteById(Guid id, CancellationToken cancellationToken = default)
    {
        var deleted = await _db.QuizAttempts
            .Where(attempt => attempt.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
        foreach (var entry in _db.ChangeTracker.Entries<QuizAttempt>()
                     .Where(item => item.Entity.Id == id)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }

        return deleted > 0;
    }

    public async Task<int> DeleteByIds(
        IReadOnlyList<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return 0;
        }

        var deleted = await _db.QuizAttempts
            .Where(attempt => distinctIds.Contains(attempt.Id))
            .ExecuteDeleteAsync(cancellationToken);
        foreach (var entry in _db.ChangeTracker.Entries<QuizAttempt>()
                     .Where(item => distinctIds.Contains(item.Entity.Id))
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }

        return deleted;
    }

    public async Task<int> DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var deletedAttempts = await _db.QuizAttempts
            .Where(attempt => attempt.QuizId == quizId)
            .ExecuteDeleteAsync(cancellationToken);
        await _db.QuizRuns
            .Where(run => run.QuizId == quizId)
            .ExecuteDeleteAsync(cancellationToken);
        foreach (var entry in _db.ChangeTracker.Entries<QuizAttempt>()
                     .Where(item => item.Entity.QuizId == quizId)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }

        foreach (var entry in _db.ChangeTracker.Entries<QuizRun>()
                     .Where(item => item.Entity.QuizId == quizId)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }

        await transaction.CommitAsync(cancellationToken);
        return deletedAttempts;
    }

    public Task SaveChanges(CancellationToken cancellationToken = default)
    {
        return _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TryUpdateProgressIfOpened(
        Guid id,
        QuizAttemptProgress progress,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var currentQuestion = progress.CurrentQuestion;
        var questionCount = progress.QuestionCount;

        // Match QuizAttempt.SaveProgress: shrinking count alone clamps an oversized current.
        // Service callers already pass both; this path is for direct repository use.
        if (currentQuestion is null && questionCount is int nextCount)
        {
            var existingCurrent = await _db.QuizAttempts
                .AsNoTracking()
                .Where(attempt => attempt.Id == id && attempt.Status == QuizAttemptStatus.Opened)
                .Select(attempt => attempt.CurrentQuestion)
                .FirstOrDefaultAsync(cancellationToken);
            if (existingCurrent > nextCount)
            {
                currentQuestion = nextCount;
            }
        }

        var updated = await _db.QuizAttempts
            .Where(attempt => attempt.Id == id && attempt.Status == QuizAttemptStatus.Opened)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(attempt => attempt.Correct, progress.Correct)
                    .SetProperty(attempt => attempt.Total, progress.Total)
                    .SetProperty(attempt => attempt.AnswersJson, progress.AnswersJson)
                    .SetProperty(attempt => attempt.GradeJson, progress.GradeJson)
                    .SetProperty(attempt => attempt.QuizSnapshotJson, progress.QuizSnapshotJson)
                    .SetProperty(attempt => attempt.FocusLossCount, progress.FocusLossCount)
                    .SetProperty(attempt => attempt.ProgressUpdatedAt, progress.Timestamp)
                    .SetProperty(attempt => attempt.ClientIpAddress, progress.ClientIpAddress)
                    .SetProperty(
                        attempt => attempt.ClientHostName,
                        attempt => attempt.ClientIpAddress == progress.ClientIpAddress
                            ? attempt.ClientHostName
                            : null)
                    .SetProperty(
                        attempt => attempt.QuestionCount,
                        attempt => questionCount ?? attempt.QuestionCount)
                    .SetProperty(
                        attempt => attempt.CurrentQuestion,
                        attempt => currentQuestion != null
                            ? Math.Min(
                                currentQuestion.Value,
                                questionCount ?? attempt.QuestionCount ?? currentQuestion.Value)
                            : attempt.CurrentQuestion),
                cancellationToken);

        var tracked = _db.QuizAttempts.Local.FirstOrDefault(attempt => attempt.Id == id);
        if (tracked is not null)
        {
            _db.Entry(tracked).State = EntityState.Detached;
        }

        return updated > 0;
    }

    public async Task<bool> TryUpdateFullName(
        Guid id,
        string fullName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        var trimmed = fullName.Trim();

        var updated = await _db.QuizAttempts
            .Where(attempt => attempt.Id == id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(attempt => attempt.FullName, trimmed),
                cancellationToken);

        var tracked = _db.QuizAttempts.Local.FirstOrDefault(attempt => attempt.Id == id);
        if (tracked is not null)
        {
            _db.Entry(tracked).State = EntityState.Detached;
        }

        return updated > 0;
    }

    public async Task<bool> TryUpdateClientHostName(
        Guid id,
        string expectedIpAddress,
        string hostName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedIpAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(hostName);
        var trimmedIp = expectedIpAddress.Trim();
        var trimmedHost = hostName.Trim();

        var updated = await _db.QuizAttempts
            .Where(attempt =>
                attempt.Id == id
                && attempt.ClientIpAddress == trimmedIp
                && (attempt.ClientHostName == null || attempt.ClientHostName != trimmedHost))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(attempt => attempt.ClientHostName, trimmedHost),
                cancellationToken);

        var tracked = _db.QuizAttempts.Local.FirstOrDefault(attempt => attempt.Id == id);
        if (tracked is not null)
        {
            _db.Entry(tracked).State = EntityState.Detached;
        }

        return updated > 0;
    }
}
