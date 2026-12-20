using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Infrastructure.Repositories;

public sealed class EfQuizRepository : IQuizRepository
{
    private readonly QuizDbContext _db;
    private readonly HashSet<Guid> _loadedQuestionIds = [];
    private readonly HashSet<Guid> _loadedChoiceIds = [];

    public EfQuizRepository(QuizDbContext db)
    {
        _db = db;
    }

    public async Task Add(QuizAggregate quiz, CancellationToken cancellationToken = default)
    {
        _db.Quizzes.Add(quiz);
        await Persist(cancellationToken);
    }

    public async Task<QuizAggregate?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var quiz = await _db.Quizzes
            .AsSingleQuery()
            .Include(item => item.Questions)
            .ThenInclude(question => question.Choices)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        RememberLoadedChildren(quiz);
        return quiz;
    }

    public async Task<QuizAggregate?> GetByCode(string code, CancellationToken cancellationToken = default)
    {
        var quiz = await _db.Quizzes
            .AsSingleQuery()
            .Include(item => item.Questions)
            .ThenInclude(question => question.Choices)
            .FirstOrDefaultAsync(item => item.Code == code, cancellationToken);

        RememberLoadedChildren(quiz);
        return quiz;
    }

    public Task<bool> IsCodeTaken(string code, Guid? exceptQuizId = null, CancellationToken cancellationToken = default)
    {
        var query = _db.Quizzes.AsNoTracking().Where(quiz => quiz.Code == code);
        if (exceptQuizId is Guid id)
        {
            query = query.Where(quiz => quiz.Id != id);
        }

        return query.AnyAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<QuizSummary>> ListSummaries(CancellationToken cancellationToken = default)
    {
        var quizzes = await _db.Quizzes
            .AsNoTracking()
            .Select(quiz => new QuizSummary(quiz.Id, quiz.Title, quiz.UpdatedAt))
            .ToListAsync(cancellationToken);

        return quizzes
            .OrderByDescending(quiz => quiz.UpdatedAt)
            .ToList();
    }

    public async Task<IReadOnlyList<QuizLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default)
    {
        var quizzes = await _db.Quizzes
            .Include(quiz => quiz.Questions)
            .ThenInclude(question => question.Choices)
            .AsSplitQuery()
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var entries = quizzes
            .Select(quiz => new QuizLibraryEntry(
                quiz.Id,
                quiz.Title,
                quiz.UpdatedAt,
                quiz.FolderId,
                quiz.CreatedAt,
                quiz.Code,
                quiz.Mode,
                null,
                quiz.IsReady()))
            .ToList();

        // SQLite cannot translate MAX/ORDER BY over DateTimeOffset; aggregate attempts in memory.
        var attempts = await _db.QuizAttempts
            .AsNoTracking()
            .Select(attempt => new AttemptActivityRow(attempt.QuizId, attempt.SubmittedAt ?? attempt.OpenedAt))
            .ToListAsync(cancellationToken);

        var lastAttemptByQuiz = new Dictionary<Guid, DateTimeOffset>();
        foreach (var attempt in attempts)
        {
            if (!lastAttemptByQuiz.TryGetValue(attempt.QuizId, out var existing) || attempt.ActivityAt > existing)
            {
                lastAttemptByQuiz[attempt.QuizId] = attempt.ActivityAt;
            }
        }

        return entries
            .Select(quiz => lastAttemptByQuiz.TryGetValue(quiz.Id, out var lastAt)
                ? quiz with { LastAttemptAt = lastAt }
                : quiz)
            .OrderByDescending(quiz => quiz.UpdatedAt)
            .ToList();
    }

    public async Task AddFolder(QuizFolder folder, CancellationToken cancellationToken = default)
    {
        _db.QuizFolders.Add(folder);
        await Persist(cancellationToken);
    }

    public Task<QuizFolder?> GetFolderById(Guid id, CancellationToken cancellationToken = default)
    {
        return _db.QuizFolders.FirstOrDefaultAsync(folder => folder.Id == id, cancellationToken);
    }

    public Task<QuizFolder?> FindFolderByName(string name, CancellationToken cancellationToken = default)
    {
        return _db.QuizFolders.FirstOrDefaultAsync(folder => folder.Name == name, cancellationToken);
    }

    public async Task<IReadOnlyList<QuizFolderSummary>> ListFolders(CancellationToken cancellationToken = default)
    {
        var folders = await _db.QuizFolders
            .AsNoTracking()
            .Select(folder => new QuizFolderSummary(folder.Id, folder.Name, folder.UpdatedAt))
            .ToListAsync(cancellationToken);

        return folders
            .OrderBy(folder => folder.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task Remove(QuizAggregate quiz, CancellationToken cancellationToken = default)
    {
        _db.Quizzes.Remove(quiz);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveQuizzesInFolder(Guid folderId, CancellationToken cancellationToken = default)
    {
        var quizzes = await _db.Quizzes
            .Where(quiz => quiz.FolderId == folderId)
            .ToListAsync(cancellationToken);

        _db.Quizzes.RemoveRange(quizzes);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveFolder(QuizFolder folder, CancellationToken cancellationToken = default)
    {
        _db.QuizFolders.Remove(folder);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveChanges(CancellationToken cancellationToken = default)
    {
        MarkNewChildrenAsAdded();
        await Persist(cancellationToken);
    }

    private async Task Persist(CancellationToken cancellationToken)
    {
        try
        {
            await ThrowIfJoinCodeTaken(cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await ThrowIfDuplicateFolderName(CancellationToken.None);
            await ThrowIfJoinCodeTaken(CancellationToken.None);
            throw;
        }
    }

    private async Task ThrowIfDuplicateFolderName(CancellationToken cancellationToken)
    {
        var pendingFolders = _db.ChangeTracker.Entries<QuizFolder>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToList();
        if (pendingFolders.Count == 0)
        {
            return;
        }

        var existingFolders = await _db.QuizFolders
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        foreach (var folder in pendingFolders)
        {
            var conflict = existingFolders.FirstOrDefault(existing =>
                existing.Id != folder.Id && existing.Name == folder.Name);
            if (conflict is not null)
            {
                throw new InvalidQuizException($"Папка «{folder.Name}» уже существует.");
            }
        }
    }

    private async Task ThrowIfJoinCodeTaken(CancellationToken cancellationToken)
    {
        var pending = _db.ChangeTracker.Entries<QuizAggregate>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToList();

        foreach (var quiz in pending)
        {
            var quizTaken = await _db.Quizzes.AsNoTracking()
                .AnyAsync(item => item.Code == quiz.Code && item.Id != quiz.Id, cancellationToken);
            var crosswordTaken = await _db.Crosswords.AsNoTracking()
                .AnyAsync(crossword => crossword.Code == quiz.Code, cancellationToken);
            var typingTaken = await _db.TypingTexts.AsNoTracking()
                .AnyAsync(text => text.Code == quiz.Code, cancellationToken);
            var catalogTaken = await _db.TypingCatalogConfigs.AsNoTracking()
                .AnyAsync(config => config.Code == quiz.Code, cancellationToken);
            var taken = quizTaken || crosswordTaken || typingTaken;
            if (taken || catalogTaken || BuiltInTypingCodes.IsTaken(quiz.Code))
            {
                throw new InvalidQuizException($"Код «{quiz.Code}» уже занят.");
            }
        }
    }

    private void RememberLoadedChildren(QuizAggregate? quiz)
    {
        // Accumulate across GetById/GetByCode calls on the same scoped repository.
        // Clearing here broke "load source, then save a new quiz" (variant creation):
        // MarkNewChildrenAsAdded forced the still-tracked source questions back to Added
        // and SQLite raised UNIQUE on Questions.Id.
        if (quiz is null)
        {
            return;
        }

        foreach (var question in quiz.Questions)
        {
            _loadedQuestionIds.Add(question.Id);
            foreach (var choice in question.Choices)
            {
                _loadedChoiceIds.Add(choice.Id);
            }
        }
    }

    private void MarkNewChildrenAsAdded()
    {
        foreach (var entry in _db.ChangeTracker.Entries<Question>())
        {
            if (entry.State is EntityState.Deleted or EntityState.Detached)
            {
                continue;
            }

            if (!_loadedQuestionIds.Contains(entry.Entity.Id))
            {
                entry.State = EntityState.Added;
            }
        }

        foreach (var entry in _db.ChangeTracker.Entries<Choice>())
        {
            if (entry.State is EntityState.Deleted or EntityState.Detached)
            {
                continue;
            }

            if (!_loadedChoiceIds.Contains(entry.Entity.Id))
            {
                entry.State = EntityState.Added;
            }
        }
    }

    private sealed record AttemptActivityRow(Guid QuizId, DateTimeOffset ActivityAt);
}
