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

    [Test]
    public void Empty_LeavesWindowGeometryUnset()
    {
        Assert.That(UiPreferences.Empty.WindowX, Is.Null);
        Assert.That(UiPreferences.Empty.WindowY, Is.Null);
        Assert.That(UiPreferences.Empty.WindowWidth, Is.Null);
        Assert.That(UiPreferences.Empty.WindowHeight, Is.Null);
        Assert.That(UiPreferences.Empty.WindowMaximized, Is.False);
    }

    [Test]
    public void Normalized_KeepsNullWindowGeometry()
    {
        var normalized = UiPreferences.Empty.Normalized();

        Assert.That(normalized.WindowX, Is.Null);
        Assert.That(normalized.WindowY, Is.Null);
        Assert.That(normalized.WindowWidth, Is.Null);
        Assert.That(normalized.WindowHeight, Is.Null);
    }

    [Test]
    public void Normalized_ClampsWindowSize()
    {
        var tooSmall = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowWidth: 10,
            WindowHeight: 20).Normalized();
        var tooLarge = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowWidth: 50000,
            WindowHeight: 50000).Normalized();

        Assert.That(tooSmall.WindowWidth, Is.EqualTo(UiPreferences.MinWindowWidth));
        Assert.That(tooSmall.WindowHeight, Is.EqualTo(UiPreferences.MinWindowHeight));
        Assert.That(tooLarge.WindowWidth, Is.EqualTo(UiPreferences.MaxWindowWidth));
        Assert.That(tooLarge.WindowHeight, Is.EqualTo(UiPreferences.MaxWindowHeight));
    }

    [Test]
    public void Normalized_InvalidWindowSize_ClearsToNull()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowWidth: double.NaN,
            WindowHeight: double.NegativeInfinity).Normalized();

        Assert.That(normalized.WindowWidth, Is.Null);
        Assert.That(normalized.WindowHeight, Is.Null);
    }

    [Test]
    public void Normalized_KeepsWindowMaximized()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowMaximized: true).Normalized();

        Assert.That(normalized.WindowMaximized, Is.True);
    }

    [Test]
    public void Normalized_InvalidCoordinates_ClearToNull()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowX: double.NaN,
            WindowY: double.PositiveInfinity).Normalized();

        Assert.That(normalized.WindowX, Is.Null);
        Assert.That(normalized.WindowY, Is.Null);
    }

    [Test]
    public void Empty_UsesDefaultAttemptsNameColumnWidth()
    {
        Assert.That(
            UiPreferences.Empty.AttemptsNameColumnWidth,
            Is.EqualTo(UiPreferences.DefaultAttemptsNameColumnWidth));
        Assert.That(UiPreferences.DefaultAttemptsNameColumnWidth, Is.EqualTo(200));
    }

    [Test]
    public void Normalized_ClampsAttemptsNameColumnWidth()
    {
        var tooSmall = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            AttemptsNameColumnWidth: 10).Normalized();
        var tooLarge = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            AttemptsNameColumnWidth: 5000).Normalized();

        Assert.That(tooSmall.AttemptsNameColumnWidth, Is.EqualTo(UiPreferences.MinAttemptsNameColumnWidth));
        Assert.That(tooLarge.AttemptsNameColumnWidth, Is.EqualTo(UiPreferences.MaxAttemptsNameColumnWidth));
    }

    [Test]
    public void Normalized_InvalidAttemptsNameColumnWidth_FallsBackToDefault()
    {
        var normalized = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            AttemptsNameColumnWidth: double.NaN).Normalized();

        Assert.That(
            normalized.AttemptsNameColumnWidth,
            Is.EqualTo(UiPreferences.DefaultAttemptsNameColumnWidth));
    }
}
