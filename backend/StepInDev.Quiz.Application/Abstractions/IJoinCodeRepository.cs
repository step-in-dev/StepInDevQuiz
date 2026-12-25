namespace StepInDev.Quiz.Application.Abstractions;

public interface IJoinCodeRepository
{
    Task<JoinCodeTarget> ResolveUserCode(string code, CancellationToken cancellationToken = default);

    Task<bool> IsCodeTaken(string code, CancellationToken cancellationToken = default);
}
