using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

internal sealed class FakeTakingPreferencesStore : ITakingPreferencesStore
{
    private TakingPreferences _preferences;

    public FakeTakingPreferencesStore(TakingPreferences? preferences = null)
    {
        _preferences = preferences ?? TakingPreferences.Empty;
    }

    public Task<TakingPreferences> Load(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_preferences);
    }

    public Task Save(TakingPreferences preferences, CancellationToken cancellationToken = default)
    {
        _preferences = preferences.Normalized();
        return Task.CompletedTask;
    }

    public Task<TakingPreferences> Update(
        Func<TakingPreferences, TakingPreferences> update,
        CancellationToken cancellationToken = default)
    {
        _preferences = update(_preferences).Normalized();
        return Task.FromResult(_preferences);
    }
}
