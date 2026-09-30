namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizTakingService
{
    Task<IReadOnlyList<QuizSummary>> List(CancellationToken cancellationToken = default);

    Task<StudentTestDocument> GetStudentDocument(Guid id, CancellationToken cancellationToken = default);

    Task<QuizGrade> Grade(Guid id, QuizSubmission submission, CancellationToken cancellationToken = default);
}
