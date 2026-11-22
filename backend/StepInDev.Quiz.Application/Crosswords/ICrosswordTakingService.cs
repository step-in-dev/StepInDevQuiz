namespace StepInDev.Quiz.Application.Crosswords;

public interface ICrosswordTakingService
{
    Task<StudentCrosswordDocument> GetStudentDocument(
        string code,
        CancellationToken cancellationToken = default);
}
