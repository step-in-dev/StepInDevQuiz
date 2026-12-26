using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed class EfTypingAttemptRepository : ITypingAttemptRepository
{
    private readonly QuizDbContext _db;

    public EfTypingAttemptRepository(QuizDbContext db)
    {
        _db = db;
    }

    public async Task Add(TypingAttempt attempt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        if (attempt.RunId == Guid.Empty)
        {
            throw new QuizAttemptInvalidException("Попытка не связана с группой.");
        }

        try
        {
            await _db.TypingAttempts.AddAsync(attempt, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            _db.Entry(attempt).State = EntityState.Detached;
            var exists = await _db.TypingAttempts
                .AsNoTracking()
                .AnyAsync(row => row.Id == attempt.Id, CancellationToken.None);
            if (exists)
            {
                throw new QuizAttemptConflictException("Попытка уже отправлена.", ex);
            }

            throw;
        }
    }

    public Task<TypingAttempt?> GetById(Guid id, CancellationToken cancellationToken = default) =>
        _db.TypingAttempts.AsNoTracking().FirstOrDefaultAsync(attempt => attempt.Id == id, cancellationToken);

    public async Task<IReadOnlyList<TypingAttemptSummary>> ListByTextId(
        Guid typingTextId,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.TypingAttempts
            .AsNoTracking()
            .Where(attempt => attempt.TypingTextId == typingTextId);
        if (runId is Guid run)
        {
            query = query.Where(attempt => attempt.RunId == run);
        }

        var rows = await query
            .Select(attempt => new TypingAttemptSummary(
                attempt.Id,
                attempt.FullName,
                attempt.Status,
                attempt.OpenedAt,
                attempt.SubmittedAt,
                attempt.ProgressUpdatedAt,
                attempt.TypedChars,
                attempt.TotalChars,
                attempt.ElapsedMs,
                attempt.ErrorCount,
                attempt.Cpm,
                attempt.Accuracy,
                attempt.WeakChars,
                attempt.ClientIpAddress,
                attempt.ClientHostName,
                attempt.RunId))
            .ToListAsync(cancellationToken);
        return rows
            .OrderByDescending(attempt => attempt.OpenedAt)
            .ToList();
    }

    public async Task<bool> DeleteById(Guid id, CancellationToken cancellationToken = default)
    {
        var deleted = await _db.TypingAttempts
            .Where(attempt => attempt.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
        DetachByIds([id]);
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

        var deleted = await _db.TypingAttempts
            .Where(attempt => distinctIds.Contains(attempt.Id))
            .ExecuteDeleteAsync(cancellationToken);
        DetachByIds(distinctIds);
        return deleted;
    }

    public async Task<int> DeleteByTextId(Guid typingTextId, CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        var deletedAttempts = await _db.TypingAttempts
            .Where(attempt => attempt.TypingTextId == typingTextId)
            .ExecuteDeleteAsync(cancellationToken);
        await _db.TypingRuns
            .Where(run => run.TypingTextId == typingTextId)
            .ExecuteDeleteAsync(cancellationToken);
        DetachByTextId(typingTextId);
        await transaction.CommitAsync(cancellationToken);
        return deletedAttempts;
    }

    public async Task<bool> TryUpdateProgressIfOpened(
        Guid id,
        int typedChars,
        int totalChars,
        DateTimeOffset timestamp,
        string? clientIpAddress,
        CancellationToken cancellationToken = default)
    {
        var updated = await _db.TypingAttempts
            .Where(attempt => attempt.Id == id && attempt.Status == QuizAttemptStatus.Opened)
            .Where(attempt => attempt.TypedChars == null || attempt.TypedChars <= typedChars)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(attempt => attempt.TypedChars, typedChars)
                    .SetProperty(
                        attempt => attempt.TotalChars,
                        attempt => attempt.TotalChars == null || attempt.TotalChars < totalChars
                            ? totalChars
                            : attempt.TotalChars)
                    .SetProperty(attempt => attempt.ProgressUpdatedAt, timestamp)
                    .SetProperty(
                        attempt => attempt.ClientIpAddress,
                        attempt => clientIpAddress ?? attempt.ClientIpAddress)
                    .SetProperty(
                        attempt => attempt.ClientHostName,
                        attempt => clientIpAddress == null || attempt.ClientIpAddress == clientIpAddress
                            ? attempt.ClientHostName
                            : null),
                cancellationToken);
        DetachSingle(id);
        return updated > 0;
    }

    public async Task<bool> TrySubmitIfOpened(
        TypingAttempt attempt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        var updated = await _db.TypingAttempts
            .Where(row => row.Id == attempt.Id && row.Status == QuizAttemptStatus.Opened)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, QuizAttemptStatus.Submitted)
                    .SetProperty(row => row.SubmittedAt, attempt.SubmittedAt)
                    .SetProperty(row => row.ElapsedMs, attempt.ElapsedMs)
                    .SetProperty(row => row.TotalKeystrokes, attempt.TotalKeystrokes)
                    .SetProperty(row => row.CorrectKeystrokes, attempt.CorrectKeystrokes)
                    .SetProperty(row => row.ErrorCount, attempt.ErrorCount)
                    .SetProperty(row => row.Cpm, attempt.Cpm)
                    .SetProperty(row => row.Accuracy, attempt.Accuracy)
                    .SetProperty(row => row.WeakChars, attempt.WeakChars)
                    .SetProperty(row => row.TypedChars, attempt.TypedChars)
                    .SetProperty(row => row.TotalChars, attempt.TotalChars)
                    .SetProperty(
                        row => row.ClientIpAddress,
                        row => attempt.ClientIpAddress ?? row.ClientIpAddress)
                    .SetProperty(
                        row => row.ClientHostName,
                        row => attempt.ClientIpAddress == null || row.ClientIpAddress == attempt.ClientIpAddress
                            ? row.ClientHostName
                            : null),
                cancellationToken);
        DetachSingle(attempt.Id);
        return updated > 0;
    }

    public async Task<bool> TryUpdateFullName(
        Guid id,
        string fullName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        var trimmed = fullName.Trim();

        var updated = await _db.TypingAttempts
            .Where(attempt => attempt.Id == id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(attempt => attempt.FullName, trimmed),
                cancellationToken);
        DetachSingle(id);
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

        var updated = await _db.TypingAttempts
            .Where(attempt =>
                attempt.Id == id
                && attempt.ClientIpAddress == trimmedIp
                && (attempt.ClientHostName == null || attempt.ClientHostName != trimmedHost))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(attempt => attempt.ClientHostName, trimmedHost),
                cancellationToken);
        DetachSingle(id);
        return updated > 0;
    }

    private void DetachSingle(Guid id)
    {
        var tracked = _db.TypingAttempts.Local.FirstOrDefault(attempt => attempt.Id == id);
        if (tracked is not null)
        {
            _db.Entry(tracked).State = EntityState.Detached;
        }
    }

    private void DetachByIds(IReadOnlyCollection<Guid> ids)
    {
        foreach (var entry in _db.ChangeTracker.Entries<TypingAttempt>()
                     .Where(item => ids.Contains(item.Entity.Id))
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private void DetachByTextId(Guid typingTextId)
    {
        foreach (var entry in _db.ChangeTracker.Entries<TypingAttempt>()
                     .Where(item => item.Entity.TypingTextId == typingTextId)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }

        foreach (var entry in _db.ChangeTracker.Entries<TypingRun>()
                     .Where(item => item.Entity.TypingTextId == typingTextId)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }
    }
}
