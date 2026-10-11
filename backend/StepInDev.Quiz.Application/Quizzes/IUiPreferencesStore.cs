namespace StepInDev.Quiz.Application.Quizzes;

public interface IUiPreferencesStore
{
    Task<UiPreferences> Load(CancellationToken cancellationToken = default);

    Task Save(UiPreferences preferences, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically loads UI preferences, applies <paramref name="update"/>, and saves the result.
    /// </summary>
    Task<UiPreferences> Update(
        Func<UiPreferences, UiPreferences> update,
        CancellationToken cancellationToken = default);
}
