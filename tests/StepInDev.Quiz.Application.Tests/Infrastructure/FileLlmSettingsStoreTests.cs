using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Infrastructure.Llm;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class FileLlmSettingsStoreTests
{
    [Test]
    public async Task SaveAndLoad_RoundTripNormalizedSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-settings.json");
        var store = new FileLlmSettingsStore(path);

        try
        {
            await store.Save(new LlmSettings(
                "https://api.deepseek.com/v1/chat/completions/",
                " secret-key ",
                " deepseek-flash "));
            var loaded = await store.Load();

            Assert.That(loaded.BaseUrl, Is.EqualTo("https://api.deepseek.com/v1"));
            Assert.That(loaded.ApiKey, Is.EqualTo("secret-key"));
            Assert.That(loaded.Model, Is.EqualTo("deepseek-flash"));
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
    public async Task Load_MissingFile_ReturnsEmptySettings()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "missing.json");
        var store = new FileLlmSettingsStore(path);

        var loaded = await store.Load();

        Assert.That(loaded, Is.EqualTo(LlmSettings.Empty));
    }
}
