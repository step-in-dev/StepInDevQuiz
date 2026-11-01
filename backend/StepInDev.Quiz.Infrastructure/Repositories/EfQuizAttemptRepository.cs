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
                attempt.ClientIpAddress))
            .ToListAsync(cancellationToken);
        return rows
            .OrderByDescending(attempt => attempt.OpenedAt)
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
}
