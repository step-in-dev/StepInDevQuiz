namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizPackageService
{
    Task<byte[]> Export(
        IReadOnlyList<Guid> quizIds,
        IReadOnlyList<string> folderNames,
        CancellationToken cancellationToken = default);

    Task<QuizPackageImportResult> Import(Stream packageStream, CancellationToken cancellationToken = default);
}
