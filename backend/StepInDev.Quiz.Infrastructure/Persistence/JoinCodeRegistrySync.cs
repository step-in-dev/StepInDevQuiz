using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Domain.Typing;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Infrastructure.Persistence;

internal static class JoinCodeRegistrySync
{
    public static int SaveChanges(QuizDbContext db, Func<int> baseSave)
    {
        var batch = Stage(db);
        try
        {
            return baseSave();
        }
        catch (DbUpdateException)
        {
            Revert(db, batch.Staged);
            ThrowIfInBatchConflict(batch.PendingWrites);
            ThrowIfStoredConflict(db, batch.PendingWrites);
            throw;
        }
        catch
        {
            Revert(db, batch.Staged);
            throw;
        }
    }

    public static async Task<int> SaveChangesAsync(
        QuizDbContext db,
        Func<Task<int>> baseSaveAsync)
    {
        var batch = Stage(db);
        try
        {
            return await baseSaveAsync();
        }
        catch (DbUpdateException)
        {
            Revert(db, batch.Staged);
            ThrowIfInBatchConflict(batch.PendingWrites);
            await ThrowIfStoredConflictAsync(db, batch.PendingWrites);
            throw;
        }
        catch
        {
            Revert(db, batch.Staged);
            throw;
        }
    }

    private static StagedBatch Stage(QuizDbContext db)
    {
        db.ChangeTracker.DetectChanges();

        var pendingOwners = CollectPendingOwners(db);
        var staged = new List<StagedRecord>();
        var pendingWrites = new List<OwnerDescriptor>();

        foreach (var (entry, owner) in pendingOwners)
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    StageAdded(db, owner, staged, pendingWrites);
                    break;
                case EntityState.Modified:
                    StageModified(db, entry, owner, staged, pendingWrites);
                    break;
                case EntityState.Deleted:
                    StageDeleted(db, owner, staged);
                    break;
            }
        }

        return new StagedBatch(staged, pendingWrites);
    }

    private static List<(EntityEntry Entry, OwnerDescriptor Owner)> CollectPendingOwners(QuizDbContext db)
    {
        var owners = new List<(EntityEntry, OwnerDescriptor)>();
        foreach (var entry in db.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            if (!TryDescribeOwner(entry, out var owner))
            {
                continue;
            }

            owners.Add((entry, owner));
        }

        return owners;
    }

    private static void StageAdded(
        QuizDbContext db,
        OwnerDescriptor owner,
        List<StagedRecord> staged,
        List<OwnerDescriptor> pendingWrites)
    {
        var existing = FindLocal(db, owner);
        if (existing is not null)
        {
            StageLocalCodeUpdate(db, existing, owner.Code, staged);
        }
        else
        {
            var record = CreateStub(owner, owner.Code);
            db.JoinCodes.Add(record);
            staged.Add(new StagedRecord(record, WasNew: true, string.Empty, EntityState.Detached));
        }

        pendingWrites.Add(owner);
    }

    private static void StageModified(
        QuizDbContext db,
        EntityEntry entry,
        OwnerDescriptor owner,
        List<StagedRecord> staged,
        List<OwnerDescriptor> pendingWrites)
    {
        var codeProperty = entry.Property("Code");
        if (!codeProperty.IsModified
            || string.Equals(codeProperty.OriginalValue as string, owner.Code, StringComparison.Ordinal))
        {
            return;
        }

        var existing = FindLocal(db, owner);
        if (existing is not null)
        {
            StageLocalCodeUpdate(db, existing, owner.Code, staged);
        }
        else
        {
            var stub = CreateStub(owner, owner.Code);
            var recordEntry = db.JoinCodes.Attach(stub);
            recordEntry.Property(record => record.Code).IsModified = true;
            staged.Add(new StagedRecord(stub, WasNew: true, string.Empty, EntityState.Detached));
        }

        pendingWrites.Add(owner);
    }

    private static void StageDeleted(
        QuizDbContext db,
        OwnerDescriptor owner,
        List<StagedRecord> staged)
    {
        var existing = FindLocal(db, owner);
        if (existing is not null)
        {
            var recordEntry = db.Entry(existing);
            staged.Add(new StagedRecord(existing, WasNew: false, existing.Code, recordEntry.State));
            recordEntry.State = EntityState.Deleted;
            return;
        }

        var stub = CreateStub(owner, string.Empty);
        db.Entry(stub).State = EntityState.Deleted;
        staged.Add(new StagedRecord(stub, WasNew: true, string.Empty, EntityState.Detached));
    }

    private static void StageLocalCodeUpdate(
        QuizDbContext db,
        JoinCodeRecord existing,
        string code,
        List<StagedRecord> staged)
    {
        var recordEntry = db.Entry(existing);
        staged.Add(new StagedRecord(existing, WasNew: false, existing.Code, recordEntry.State));
        existing.Code = code;
        if (recordEntry.State == EntityState.Deleted)
        {
            recordEntry.State = EntityState.Modified;
        }
        else if (recordEntry.State != EntityState.Added)
        {
            recordEntry.Property(record => record.Code).IsModified = true;
        }
    }

    private static JoinCodeRecord CreateStub(OwnerDescriptor owner, string code) =>
        new()
        {
            EntityType = owner.EntityType,
            EntityId = owner.EntityId,
            Code = code
        };

    private static JoinCodeRecord? FindLocal(QuizDbContext db, OwnerDescriptor owner) =>
        db.JoinCodes.Local.FirstOrDefault(record =>
            string.Equals(record.EntityType, owner.EntityType, StringComparison.Ordinal)
            && string.Equals(record.EntityId, owner.EntityId, StringComparison.Ordinal));

    private static void Revert(QuizDbContext db, List<StagedRecord> staged)
    {
        foreach (var item in staged)
        {
            var entry = db.Entry(item.Record);
            if (item.WasNew)
            {
                entry.State = EntityState.Detached;
                continue;
            }

            item.Record.Code = item.PreviousCode;
            entry.State = item.PreviousState;
        }
    }

    private static void ThrowIfInBatchConflict(List<OwnerDescriptor> pendingWrites)
    {
        if (pendingWrites.Count < 2)
        {
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var duplicate = pendingWrites.FirstOrDefault(write => !seen.Add(write.Code));
        if (duplicate is not null)
        {
            throw duplicate.CreateConflictException(duplicate.Code);
        }
    }

    private static void ThrowIfStoredConflict(QuizDbContext db, List<OwnerDescriptor> pendingWrites)
    {
        if (pendingWrites.Count == 0)
        {
            return;
        }

        var existing = QueryStoredByCodes(db, pendingWrites).ToList();
        ThrowIfAnyConflict(pendingWrites, existing);
    }

    private static async Task ThrowIfStoredConflictAsync(QuizDbContext db, List<OwnerDescriptor> pendingWrites)
    {
        if (pendingWrites.Count == 0)
        {
            return;
        }

        var existing = await QueryStoredByCodes(db, pendingWrites).ToListAsync(CancellationToken.None);
        ThrowIfAnyConflict(pendingWrites, existing);
    }

    private static IQueryable<JoinCodeRecord> QueryStoredByCodes(
        QuizDbContext db,
        List<OwnerDescriptor> pendingWrites)
    {
        var codes = pendingWrites.Select(write => write.Code).Distinct(StringComparer.Ordinal).ToList();
        return db.JoinCodes
            .AsNoTracking()
            .Where(record => codes.Contains(record.Code));
    }

    private static void ThrowIfAnyConflict(
        List<OwnerDescriptor> pendingWrites,
        List<JoinCodeRecord> existing)
    {
        foreach (var write in pendingWrites)
        {
            var taken = existing.Any(record =>
                string.Equals(record.Code, write.Code, StringComparison.Ordinal)
                && (!string.Equals(record.EntityType, write.EntityType, StringComparison.Ordinal)
                    || !string.Equals(record.EntityId, write.EntityId, StringComparison.Ordinal)));
            if (taken)
            {
                throw write.CreateConflictException(write.Code);
            }
        }
    }

    private static bool TryDescribeOwner(EntityEntry entry, out OwnerDescriptor owner)
    {
        switch (entry.Entity)
        {
            case QuizAggregate quiz:
                owner = new OwnerDescriptor(
                    JoinCodeEntityTypes.Quiz,
                    FormatGuid(quiz.Id),
                    quiz.Code,
                    static code => new InvalidQuizException($"Код «{code}» уже занят."));
                return true;
            case Crossword crossword:
                owner = new OwnerDescriptor(
                    JoinCodeEntityTypes.Crossword,
                    FormatGuid(crossword.Id),
                    crossword.Code,
                    static code => new InvalidCrosswordException($"Код «{code}» уже занят."));
                return true;
            case TypingText text:
                owner = new OwnerDescriptor(
                    JoinCodeEntityTypes.TypingText,
                    FormatGuid(text.Id),
                    text.Code,
                    static code => new InvalidTypingTextException($"Код «{code}» уже занят."));
                return true;
            case TypingCatalogConfig config:
                owner = new OwnerDescriptor(
                    JoinCodeEntityTypes.TypingCatalog,
                    config.Id.ToString(CultureInfo.InvariantCulture),
                    config.Code,
                    static code => new InvalidTypingTextException($"Код «{code}» уже занят."));
                return true;
            default:
                owner = default!;
                return false;
        }
    }

    private static string FormatGuid(Guid id) => id.ToString("D").ToUpperInvariant();

    private sealed record OwnerDescriptor(
        string EntityType,
        string EntityId,
        string Code,
        Func<string, Exception> CreateConflictException);

    private sealed record StagedRecord(
        JoinCodeRecord Record,
        bool WasNew,
        string PreviousCode,
        EntityState PreviousState);

    private sealed record StagedBatch(
        List<StagedRecord> Staged,
        List<OwnerDescriptor> PendingWrites);
}
