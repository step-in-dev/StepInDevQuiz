using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class UiPreferencesTests
{
    [Test]
    public void Empty_UsesDefaultPort()
    {
        Assert.That(UiPreferences.Empty.Port, Is.EqualTo(UiPreferences.DefaultPort));
        Assert.That(UiPreferences.DefaultPort, Is.EqualTo(38471));
    }

    [Test]
    public void Empty_UsesDefaultStartWebServerOnLaunch()
    {
        Assert.That(UiPreferences.Empty.StartWebServerOnLaunch, Is.True);
        Assert.That(UiPreferences.DefaultStartWebServerOnLaunch, Is.True);
    }

    [Test]
    public void Normalized_KeepsStartWebServerOnLaunch()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            UiPreferences.DefaultPort,
            StartWebServerOnLaunch: false).Normalized();

        Assert.That(normalized.StartWebServerOnLaunch, Is.False);
    }

    [Test]
    public void Normalized_KeepsValidPort()
    {
        var normalized = new UiPreferences(UiPreferences.DefaultTreePaneWidth, 12345).Normalized();

        Assert.That(normalized.Port, Is.EqualTo(12345));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(65536)]
    public void Normalized_InvalidPort_FallsBackToDefault(int port)
    {
        var normalized = new UiPreferences(UiPreferences.DefaultTreePaneWidth, port).Normalized();

        Assert.That(normalized.Port, Is.EqualTo(UiPreferences.DefaultPort));
    }
}
