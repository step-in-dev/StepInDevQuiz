using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeGenerationPreferencesStore : IGenerationPreferencesStore
{
    public GenerationPreferences Stored { get; set; } = GenerationPreferences.Empty;

    public Exception? SaveException { get; set; }

    public int SaveCallCount { get; private set; }

    public Task<GenerationPreferences> Load(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Stored);
    }

    public Task Save(GenerationPreferences preferences, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        cancellationToken.ThrowIfCancellationRequested();
        Persist(preferences.Normalized());
        return Task.CompletedTask;
    }

    public Task<GenerationPreferences> Update(
        Func<GenerationPreferences, GenerationPreferences> update,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        cancellationToken.ThrowIfCancellationRequested();
        var updated = update(Stored).Normalized();
        Persist(updated);
        return Task.FromResult(updated);
    }

    private void Persist(GenerationPreferences preferences)
    {
        SaveCallCount++;
        if (SaveException is not null)
        {
            throw SaveException;
        }

        Stored = preferences;
    }
}
