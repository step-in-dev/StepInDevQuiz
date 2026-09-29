using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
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
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<QuizAggregate?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        var quiz = await _db.Quizzes
            .Include(item => item.Questions)
            .ThenInclude(question => question.Choices)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        RememberLoadedChildren(quiz);
        return quiz;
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

    public async Task SaveChanges(CancellationToken cancellationToken = default)
    {
        MarkNewChildrenAsAdded();
        await _db.SaveChangesAsync(cancellationToken);
    }

    private void RememberLoadedChildren(QuizAggregate? quiz)
    {
        _loadedQuestionIds.Clear();
        _loadedChoiceIds.Clear();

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
}
