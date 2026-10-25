namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizService
{
    Task<Guid> Create(Guid? folderId = null, CancellationToken cancellationToken = default);

    Task Save(QuizContent content, CancellationToken cancellationToken = default);

    Task<QuizContent> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizSummary>> List(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default);

    Task MoveToFolder(Guid quizId, Guid? folderId, CancellationToken cancellationToken = default);

    Task Delete(Guid id, CancellationToken cancellationToken = default);

    Task<string> RegenerateCode(Guid id, CancellationToken cancellationToken = default);
}
