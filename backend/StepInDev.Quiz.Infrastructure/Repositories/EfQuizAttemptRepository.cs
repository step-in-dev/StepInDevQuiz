using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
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
        await _db.QuizAttempts.AddAsync(attempt, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<QuizAttempt?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        return _db.QuizAttempts.FirstOrDefaultAsync(attempt => attempt.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<QuizAttempt>> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        return await _db.QuizAttempts
            .AsNoTracking()
            .Where(attempt => attempt.QuizId == quizId)
            .OrderByDescending(attempt => attempt.OpenedAt)
            .ToListAsync(cancellationToken);
    }

    public Task SaveChanges(CancellationToken cancellationToken = default)
    {
        return _db.SaveChangesAsync(cancellationToken);
    }
}
