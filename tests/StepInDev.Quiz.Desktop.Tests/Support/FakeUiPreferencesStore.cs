using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeUiPreferencesStore : IUiPreferencesStore
{
    private UiPreferences _preferences = UiPreferences.Empty;

    public Task<UiPreferences> Load(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_preferences);
    }

    public Task Save(UiPreferences preferences, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        cancellationToken.ThrowIfCancellationRequested();
        _preferences = preferences;
        return Task.CompletedTask;
    }

    public async Task<UiPreferences> Update(
        Func<UiPreferences, UiPreferences> update,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        var next = update(_preferences);
        await Save(next, cancellationToken);
        return next;
    }
}
