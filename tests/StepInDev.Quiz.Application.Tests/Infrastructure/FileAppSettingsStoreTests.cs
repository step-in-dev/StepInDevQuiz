using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Infrastructure.Settings;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class FileAppSettingsStoreTests
{
    [Test]
    public async Task SaveAndLoad_RoundTripNormalizedLlmSettings()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        ILlmSettingsStore llm = store;

        try
        {
            await store.Save(new LlmSettings(
                "https://api.deepseek.com/v1/chat/completions/",
                " secret-key ",
                " deepseek-flash "));
            var loaded = await llm.Load();

            Assert.That(loaded.BaseUrl, Is.EqualTo("https://api.deepseek.com/v1"));
            Assert.That(loaded.ApiKey, Is.EqualTo("secret-key"));
            Assert.That(loaded.Model, Is.EqualTo("deepseek-flash"));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task SaveAndLoad_RoundTripsMaterialsFolder()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IGenerationPreferencesStore generation = store;

        try
        {
            await store.Save(new GenerationPreferences("  /lessons/year7  "));
            var loaded = await generation.Load();

            Assert.That(loaded.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Save_EmptyPath_ClearsRememberedFolder()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        IGenerationPreferencesStore generation = store;

        try
        {
            await store.Save(new GenerationPreferences("/lessons/year7"));
            await store.Save(GenerationPreferences.Empty);
            var loaded = await generation.Load();

            Assert.That(loaded.MaterialsFolderPath, Is.Empty);
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Save_OneSection_LeavesTheOtherIntact()
    {
        var path = SettingsPath();
        var store = new FileAppSettingsStore(path);
        ILlmSettingsStore llm = store;
        IGenerationPreferencesStore generation = store;

        try
        {
            await store.Save(new LlmSettings("https://api.deepseek.com", "secret-key", "deepseek-flash"));
            await store.Save(new GenerationPreferences("/lessons/year7"));
            await store.Save(new LlmSettings("https://openrouter.ai/api/v1", "other-key", "other-model"));

            var loadedLlm = await llm.Load();
            var loadedGeneration = await generation.Load();

            Assert.That(loadedLlm.BaseUrl, Is.EqualTo("https://openrouter.ai/api/v1"));
            Assert.That(loadedLlm.ApiKey, Is.EqualTo("other-key"));
            Assert.That(loadedLlm.Model, Is.EqualTo("other-model"));
            Assert.That(loadedGeneration.MaterialsFolderPath, Is.EqualTo("/lessons/year7"));
        }
        finally
        {
            DeleteDirectory(path);
        }
    }

    [Test]
    public async Task Load_MissingFile_ReturnsEmptySettingsAndPreferences()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "missing.json");
        var store = new FileAppSettingsStore(path);
        ILlmSettingsStore llm = store;
        IGenerationPreferencesStore generation = store;

        var loadedLlm = await llm.Load();
        var loadedGeneration = await generation.Load();

        Assert.That(loadedLlm, Is.EqualTo(LlmSettings.Empty));
        Assert.That(loadedGeneration, Is.EqualTo(GenerationPreferences.Empty));
    }

    private static string SettingsPath() =>
        Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "settings.json");

    private static void DeleteDirectory(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (directory is not null && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
