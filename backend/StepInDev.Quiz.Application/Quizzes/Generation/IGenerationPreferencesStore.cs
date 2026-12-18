namespace StepInDev.Quiz.Application.Quizzes;

public interface IGenerationPreferencesStore
{
    Task<GenerationPreferences> Load(CancellationToken cancellationToken = default);

    Task Save(GenerationPreferences preferences, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically loads generation preferences, applies <paramref name="update"/>, and saves the result.
    /// </summary>
    Task<GenerationPreferences> Update(
        Func<GenerationPreferences, GenerationPreferences> update,
        CancellationToken cancellationToken = default);
}
