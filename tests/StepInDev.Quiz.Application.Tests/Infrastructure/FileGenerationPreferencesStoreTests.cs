using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Infrastructure.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class FileGenerationPreferencesStoreTests
{
    [Test]
    public async Task SaveAndLoad_RoundTripsMaterialsFolder()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "generation-preferences.json");
        var store = new FileGenerationPreferencesStore(path);

        try
        {
            await store.Save(new GenerationPreferences("  /lessons/year7  "));
            var loaded = await store.Load();

            Assert.That(loaded.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
        }
        finally
        {
            var directory = Path.GetDirectoryName(path);
            if (directory is not null && Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Test]
    public async Task Load_MissingFile_ReturnsEmptyPreferences()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "missing.json");
        var store = new FileGenerationPreferencesStore(path);

        var loaded = await store.Load();

        Assert.That(loaded, Is.EqualTo(GenerationPreferences.Empty));
    }

    [Test]
    public async Task Save_EmptyPath_ClearsRememberedFolder()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "generation-preferences.json");
        var store = new FileGenerationPreferencesStore(path);

        try
        {
            await store.Save(new GenerationPreferences("/lessons/year7"));
            await store.Save(GenerationPreferences.Empty);
            var loaded = await store.Load();

            Assert.That(loaded.MaterialsFolderPath, Is.Empty);
        }
        finally
        {
            var directory = Path.GetDirectoryName(path);
            if (directory is not null && Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
