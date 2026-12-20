namespace StepInDev.Quiz.Application;

public interface IJoinCodeService
{
    Task<JoinCodeTarget> Resolve(string code, CancellationToken cancellationToken = default);

    Task<string> GenerateUnique(
        Guid? exceptQuizId = null,
        Guid? exceptCrosswordId = null,
        Guid? exceptTypingTextId = null,
        CancellationToken cancellationToken = default);
}
