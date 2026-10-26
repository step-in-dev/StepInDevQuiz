using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed class EfQuizImageRepository : IQuizImageRepository
{
    private readonly QuizDbContext _db;

    public EfQuizImageRepository(QuizDbContext db)
    {
        _db = db;
    }

    public Task<bool> Exists(string id, CancellationToken cancellationToken = default)
    {
        return _db.QuizImages.AsNoTracking().AnyAsync(image => image.Id == id, cancellationToken);
    }

    public async Task AddIfMissing(QuizImage image, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);

        if (await Exists(image.Id, cancellationToken))
        {
            return;
        }

        try
        {
            _db.QuizImages.Add(image);
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            var entry = _db.ChangeTracker.Entries<QuizImage>()
                .FirstOrDefault(item => item.Entity.Id == image.Id);
            if (entry is not null)
            {
                entry.State = EntityState.Detached;
            }

            if (await Exists(image.Id, CancellationToken.None))
            {
                return;
            }

            throw;
        }
    }

    public Task<QuizImage?> GetById(string id, CancellationToken cancellationToken = default)
    {
        return _db.QuizImages.AsNoTracking().FirstOrDefaultAsync(image => image.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, QuizImageMetadata>> GetMetadata(
        IEnumerable<string> ids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var distinct = ids
            .Where(id => !string.IsNullOrWhiteSpace(id) && QuizImage.IsValidId(id))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (distinct.Count == 0)
        {
            return new Dictionary<string, QuizImageMetadata>(StringComparer.Ordinal);
        }

        var rows = await _db.QuizImages
            .AsNoTracking()
            .Where(image => distinct.Contains(image.Id))
            .Select(image => new QuizImageMetadata(image.Id, image.ContentType, image.Width, image.Height))
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(row => row.Id, StringComparer.Ordinal);
    }

    public async Task PurgeUnreferenced(CancellationToken cancellationToken = default)
    {
        var referenced = await _db.Questions
            .AsNoTracking()
            .Where(question => question.ImageId != null)
            .Select(question => question.ImageId!)
            .Distinct()
            .ToListAsync(cancellationToken);

        var referencedSet = referenced.ToHashSet(StringComparer.Ordinal);
        var orphans = await _db.QuizImages
            .Where(image => !referencedSet.Contains(image.Id))
            .ToListAsync(cancellationToken);

        if (orphans.Count == 0)
        {
            return;
        }

        _db.QuizImages.RemoveRange(orphans);
        await _db.SaveChangesAsync(cancellationToken);
    }
}
