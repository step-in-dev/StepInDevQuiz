namespace StepInDev.Quiz.Application.Quizzes;

public interface ITakingPreferencesStore
{
    Task<TakingPreferences> Load(CancellationToken cancellationToken = default);

    Task Save(TakingPreferences preferences, CancellationToken cancellationToken = default);

    Task<TakingPreferences> Update(
        Func<TakingPreferences, TakingPreferences> update,
        CancellationToken cancellationToken = default);
}
