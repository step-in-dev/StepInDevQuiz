using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Abstractions;

public interface IMarkScaleRepository
{
    Task<IReadOnlyList<MarkScale>> List(CancellationToken cancellationToken = default);

    Task<MarkScale?> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<bool> Exists(Guid id, CancellationToken cancellationToken = default);

    Task<Guid?> GetDefaultId(CancellationToken cancellationToken = default);

    Task<MarkScale?> FindByName(string name, CancellationToken cancellationToken = default);

    Task Add(MarkScale scale, CancellationToken cancellationToken = default);

    Task Remove(MarkScale scale, CancellationToken cancellationToken = default);

    Task<int> CountQuizzesUsing(Guid markScaleId, CancellationToken cancellationToken = default);

    Task SaveChanges(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs <paramref name="action"/> inside a DB transaction and commits on success.
    /// </summary>
    Task InTransaction(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default);
}
