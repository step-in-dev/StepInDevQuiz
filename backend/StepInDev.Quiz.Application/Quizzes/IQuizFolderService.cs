namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizFolderService
{
    Task<IReadOnlyList<QuizFolderSummary>> List(CancellationToken cancellationToken = default);

    Task<Guid> Create(string name, CancellationToken cancellationToken = default);

    Task Rename(Guid id, string name, CancellationToken cancellationToken = default);

    Task Delete(Guid id, CancellationToken cancellationToken = default);
}
