namespace StepInDev.Quiz.Application.Typing;

public interface ITypingTakingService
{
    Task<StudentTypingTextDocument> GetStudentText(
        string code,
        Guid? attemptId = null,
        CancellationToken cancellationToken = default);

    Task<StudentTypingCatalogDocument> GetStudentCatalog(
        string code,
        CancellationToken cancellationToken = default);

    Task<StudentTypingTextDocument> GetStudentCatalogText(
        string catalogCode,
        string itemId,
        CancellationToken cancellationToken = default);
}
