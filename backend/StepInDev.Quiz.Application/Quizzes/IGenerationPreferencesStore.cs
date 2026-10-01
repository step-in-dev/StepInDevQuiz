namespace StepInDev.Quiz.Application.Quizzes;

public interface IGenerationPreferencesStore
{
    Task<GenerationPreferences> Load(CancellationToken cancellationToken = default);

    Task Save(GenerationPreferences preferences, CancellationToken cancellationToken = default);
}
