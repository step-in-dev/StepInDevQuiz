using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class LlmSettingsTests
{
    [Test]
    public void NormalizeBaseUrl_TrimsTrailingSlash()
    {
        Assert.That(
            LlmSettings.NormalizeBaseUrl("https://api.deepseek.com/"),
            Is.EqualTo("https://api.deepseek.com"));
    }

    [Test]
    public void NormalizeBaseUrl_StripsChatCompletionsSuffix()
    {
        Assert.That(
            LlmSettings.NormalizeBaseUrl("https://opencode.ai/zen/go/v1/chat/completions"),
            Is.EqualTo("https://opencode.ai/zen/go/v1"));
        Assert.That(
            LlmSettings.NormalizeBaseUrl("https://openrouter.ai/api/v1/chat/completions/"),
            Is.EqualTo("https://openrouter.ai/api/v1"));
    }

    [Test]
    public void IsConfigured_RequiresAllFields()
    {
        Assert.That(new LlmSettings("https://api.deepseek.com", "key", "deepseek-flash").IsConfigured, Is.True);
        Assert.That(new LlmSettings("https://api.deepseek.com", "key", " ").IsConfigured, Is.False);
        Assert.That(LlmSettings.Empty.IsConfigured, Is.False);
    }
}
