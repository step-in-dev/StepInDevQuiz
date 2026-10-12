namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizDraftService
{
    Task<Guid> Create(Guid? folderId = null, CancellationToken cancellationToken = default);

    Task Save(QuizDraft draft, CancellationToken cancellationToken = default);

    Task<QuizDraft> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizSummary>> List(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizLibraryEntry>> ListLibrary(CancellationToken cancellationToken = default);

    Task MoveToFolder(Guid quizId, Guid? folderId, CancellationToken cancellationToken = default);

    Task Delete(Guid id, CancellationToken cancellationToken = default);

    Task<string> RegenerateCode(Guid id, CancellationToken cancellationToken = default);
}
