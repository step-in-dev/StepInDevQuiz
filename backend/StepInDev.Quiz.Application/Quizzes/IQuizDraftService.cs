namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizDraftService
{
    Task<Guid> Create(CancellationToken cancellationToken = default);

    Task Save(QuizDraft draft, CancellationToken cancellationToken = default);

    Task<QuizDraft> GetById(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizSummary>> List(CancellationToken cancellationToken = default);
}
