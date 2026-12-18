namespace StepInDev.Quiz.Application.Quizzes;

public interface IQuizPackageService
{
    Task<byte[]> Export(
        IReadOnlyList<Guid> quizIds,
        IReadOnlyList<string> folderNames,
        CancellationToken cancellationToken = default);

    QuizPackageDocument Read(Stream packageStream);

    Task<QuizPackageImportResult> Import(
        QuizPackageDocument document,
        QuizPackageImportSelection selection,
        CancellationToken cancellationToken = default);
}
