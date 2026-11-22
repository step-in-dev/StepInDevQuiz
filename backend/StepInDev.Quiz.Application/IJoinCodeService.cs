namespace StepInDev.Quiz.Application;

public interface IJoinCodeService
{
    Task<JoinCodeTarget> Resolve(string code, CancellationToken cancellationToken = default);

    Task<string> GenerateUnique(
        Guid? exceptQuizId = null,
        Guid? exceptCrosswordId = null,
        CancellationToken cancellationToken = default);
}
