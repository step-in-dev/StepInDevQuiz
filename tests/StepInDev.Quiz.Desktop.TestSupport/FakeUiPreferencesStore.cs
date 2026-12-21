using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.TestSupport;

public sealed class FakeUiPreferencesStore : IUiPreferencesStore
{
    private UiPreferences _preferences = UiPreferences.Empty;

    public int FailNextLoadCount { get; set; }

    public int FailNextUpdateCount { get; set; }

    public int UpdateCallCount { get; private set; }

    public string LoadFailureMessage { get; set; } = "Ошибка чтения";

    public string UpdateFailureMessage { get; set; } = "Ошибка сохранения";

    public Func<Task>? BeforeUpdateAsync { get; set; }

    public Task<UiPreferences> Load(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (FailNextLoadCount > 0)
        {
            FailNextLoadCount--;
            throw new InvalidOperationException(LoadFailureMessage);
        }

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
        cancellationToken.ThrowIfCancellationRequested();
        UpdateCallCount++;
        if (BeforeUpdateAsync is not null)
        {
            await BeforeUpdateAsync();
        }

        if (FailNextUpdateCount > 0)
        {
            FailNextUpdateCount--;
            throw new InvalidOperationException(UpdateFailureMessage);
        }

        var next = update(_preferences);
        await Save(next, cancellationToken);
        return next;
    }
}
