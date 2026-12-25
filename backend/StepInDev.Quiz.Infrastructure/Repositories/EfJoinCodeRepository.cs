using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed class EfJoinCodeRepository : IJoinCodeRepository
{
    private readonly QuizDbContext _db;

    public EfJoinCodeRepository(QuizDbContext db)
    {
        _db = db;
    }

    public async Task<JoinCodeTarget> ResolveUserCode(
        string code,
        CancellationToken cancellationToken = default)
    {
        var entityType = await _db.JoinCodes
            .AsNoTracking()
            .Where(record => record.Code == code)
            .Select(record => record.EntityType)
            .FirstOrDefaultAsync(cancellationToken);

        return entityType is null
            ? JoinCodeTarget.None
            : JoinCodeEntityTypes.ToTarget(entityType);
    }

    public Task<bool> IsCodeTaken(string code, CancellationToken cancellationToken = default) =>
        _db.JoinCodes.AsNoTracking().AnyAsync(record => record.Code == code, cancellationToken);
}
