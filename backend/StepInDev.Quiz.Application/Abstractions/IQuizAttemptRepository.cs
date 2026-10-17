using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Application.Abstractions;

public interface IQuizAttemptRepository
{
    Task Add(QuizAttempt attempt, CancellationToken cancellationToken = default);

    Task<QuizAttempt?> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizAttemptListRow>> ListByQuizId(
        Guid quizId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteById(Guid id, CancellationToken cancellationToken = default);

    Task<int> DeleteByQuizId(Guid quizId, CancellationToken cancellationToken = default);

    Task SaveChanges(CancellationToken cancellationToken = default);
}
