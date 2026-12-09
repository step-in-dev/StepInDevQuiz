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
        CancellationToken cancellationToken = default)
    {
        // Project without answer/grade/snapshot JSON so the teacher poll stays cheap.
        // SQLite cannot ORDER BY DateTimeOffset in SQL; sort after materialization.
        var rows = await _db.QuizAttempts
            .AsNoTracking()
            .Where(attempt => attempt.QuizId == quizId)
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
                attempt.QuestionCount))
            .ToListAsync(cancellationToken);
        return rows
            .OrderByDescending(attempt => attempt.OpenedAt)
            .ToList();
    }

    public async Task<IReadOnlyList<QuizAttemptSnapshotRow>> ListSubmittedDetailsByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        var rows = await _db.QuizAttempts
            .AsNoTracking()
            .Where(attempt =>
                attempt.QuizId == quizId
                && attempt.Status == QuizAttemptStatus.Submitted
                && attempt.SubmittedAt != null)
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
        return deleted > 0;
    }

    public Task<int> DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default)
    {
        return _db.QuizAttempts
            .Where(attempt => attempt.QuizId == quizId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public Task SaveChanges(CancellationToken cancellationToken = default)
    {
        return _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TryUpdateProgressIfOpened(
        Guid id,
        int correct,
        int total,
        string answersJson,
        string gradeJson,
        string quizSnapshotJson,
        int? focusLossCount,
        DateTimeOffset progressUpdatedAt,
        string? clientIpAddress = null,
        int? currentQuestion = null,
        int? questionCount = null,
        CancellationToken cancellationToken = default)
    {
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
                    .SetProperty(attempt => attempt.Correct, correct)
                    .SetProperty(attempt => attempt.Total, total)
                    .SetProperty(attempt => attempt.AnswersJson, answersJson)
                    .SetProperty(attempt => attempt.GradeJson, gradeJson)
                    .SetProperty(attempt => attempt.QuizSnapshotJson, quizSnapshotJson)
                    .SetProperty(attempt => attempt.FocusLossCount, focusLossCount)
                    .SetProperty(attempt => attempt.ProgressUpdatedAt, progressUpdatedAt)
                    .SetProperty(attempt => attempt.ClientIpAddress, clientIpAddress)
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
}
