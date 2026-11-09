namespace StepInDev.Quiz.Application.Quizzes;

public interface IMarkScaleService
{
    Task<IReadOnlyList<MarkScaleContent>> List(CancellationToken cancellationToken = default);

    Task SaveLibrary(IReadOnlyList<MarkScaleContent> scales, CancellationToken cancellationToken = default);

    Task SetDefaultForNewQuizzes(Guid? id, CancellationToken cancellationToken = default);

    Task<int> CountQuizzesUsing(Guid id, CancellationToken cancellationToken = default);
}
