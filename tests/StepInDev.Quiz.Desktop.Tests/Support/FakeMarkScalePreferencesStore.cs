using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeMarkScalePreferencesStore : IMarkScalePreferencesStore
{
    private MarkScalePreferences _preferences;

    public FakeMarkScalePreferencesStore(MarkScalePreferences? preferences = null)
    {
        _preferences = preferences ?? MarkScalePreferences.Empty;
    }

    public Task<MarkScalePreferences> Load(CancellationToken cancellationToken = default) =>
        Task.FromResult(_preferences);

    public Task Save(MarkScalePreferences preferences, CancellationToken cancellationToken = default)
    {
        _preferences = preferences.NormalizedAndValidated();
        return Task.CompletedTask;
    }

    public Task<MarkScalePreferences> Update(
        Func<MarkScalePreferences, MarkScalePreferences> update,
        CancellationToken cancellationToken = default)
    {
        _preferences = update(_preferences).NormalizedAndValidated();
        return Task.FromResult(_preferences);
    }
}
