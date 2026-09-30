namespace StepInDev.Quiz.Application.Llm;

public interface ILlmSettingsStore
{
    Task<LlmSettings> Load(CancellationToken cancellationToken = default);

    Task Save(LlmSettings settings, CancellationToken cancellationToken = default);
}
