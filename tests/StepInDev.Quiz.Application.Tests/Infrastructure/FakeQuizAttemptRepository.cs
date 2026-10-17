using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

internal sealed class FakeQuizAttemptRepository : IQuizAttemptRepository
{
    private readonly Dictionary<Guid, QuizAttempt> _items = [];

    public Task Add(QuizAttempt attempt, CancellationToken cancellationToken = default)
    {
        _items[attempt.Id] = attempt;
        return Task.CompletedTask;
    }

    public Task<QuizAttempt?> GetById(Guid id, CancellationToken cancellationToken = default)
    {
        _items.TryGetValue(id, out var attempt);
        return Task.FromResult(attempt);
    }

    public Task<IReadOnlyList<QuizAttemptListRow>> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<QuizAttemptListRow> attempts = _items.Values
            .Where(attempt => attempt.QuizId == quizId)
            .OrderByDescending(attempt => attempt.OpenedAt)
            .Select(attempt => new QuizAttemptListRow(
                attempt.Id,
                attempt.FullName,
                attempt.Status,
                attempt.OpenedAt,
                attempt.SubmittedAt,
                attempt.Correct,
                attempt.Total))
            .ToList();
        return Task.FromResult(attempts);
    }

    public Task SaveChanges(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
