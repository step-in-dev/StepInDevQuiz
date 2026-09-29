using StepInDev.Quiz.Application.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Abstractions;

public interface IQuizRepository
{
    Task Add(QuizAggregate quiz, CancellationToken cancellationToken = default);

    Task<QuizAggregate?> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizSummary>> ListSummaries(CancellationToken cancellationToken = default);

    Task SaveChanges(CancellationToken cancellationToken = default);
}
