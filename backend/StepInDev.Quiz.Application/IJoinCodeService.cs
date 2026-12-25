namespace StepInDev.Quiz.Application;

public interface IJoinCodeService
{
    Task<JoinCodeTarget> Resolve(string code, CancellationToken cancellationToken = default);

    Task<string> GenerateUnique(CancellationToken cancellationToken = default);
}
