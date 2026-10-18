using Avalonia;
using Avalonia.Controls;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Windowing;

namespace StepInDev.Quiz.Desktop.Tests.Windowing;

[TestFixture]
public sealed class MainWindowPlacementTests
{
    private static readonly PixelRect PrimaryWorkingArea = new(0, 0, 1920, 1080);
    private static readonly PixelRect SecondaryWorkingArea = new(1920, 0, 1920, 1080);

    [Test]
    public void IsPlacementVisible_WhenOverlapMeetsThreshold_ReturnsTrue()
    {
        var window = new PixelRect(100, 100, 800, 600);

        Assert.That(
            MainWindowPlacement.IsPlacementVisible(window, [PrimaryWorkingArea]),
            Is.True);
    }

    [Test]
    public void IsPlacementVisible_WhenOnlyOnDisconnectedMonitor_ReturnsFalse()
    {
        var window = new PixelRect(2000, 100, 800, 600);

        Assert.That(
            MainWindowPlacement.IsPlacementVisible(window, [PrimaryWorkingArea]),
            Is.False);
    }

    [Test]
    public void IsPlacementVisible_WhenOverlapBelowThreshold_ReturnsFalse()
    {
        var window = new PixelRect(1900, 1000, 800, 600);

        Assert.That(
            MainWindowPlacement.IsPlacementVisible(window, [PrimaryWorkingArea]),
            Is.False);
    }

    [Test]
    public void Resolve_ValidPosition_KeepsPositionAndAppliesSizeBeforeMaximized()
    {
        var preferences = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowX: 120,
            WindowY: 80,
            WindowWidth: 1280,
            WindowHeight: 800,
            WindowMaximized: true);

        var plan = MainWindowPlacement.Resolve(
            preferences,
            new Size(1100, 720),
            [PrimaryWorkingArea, SecondaryWorkingArea]);

        Assert.That(plan.Width, Is.EqualTo(1280));
        Assert.That(plan.Height, Is.EqualTo(800));
        Assert.That(plan.Position, Is.EqualTo(new PixelPoint(120, 80)));
        Assert.That(plan.Maximized, Is.True);
    }

    [Test]
    public void Resolve_OffScreenPosition_FallsBackWithoutPosition()
    {
        var preferences = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowX: 2500,
            WindowY: 100,
            WindowWidth: 1280,
            WindowHeight: 800,
            WindowMaximized: false);

        var plan = MainWindowPlacement.Resolve(
            preferences,
            new Size(1100, 720),
            [PrimaryWorkingArea]);

        Assert.That(plan.Width, Is.EqualTo(1280));
        Assert.That(plan.Height, Is.EqualTo(800));
        Assert.That(plan.Position, Is.Null);
        Assert.That(plan.Maximized, Is.False);
    }

    [Test]
    public void Resolve_SecondaryMonitorStillConnected_KeepsPosition()
    {
        var preferences = new UiPreferences(
            UiPreferences.DefaultTreePaneWidth,
            WindowX: 2100,
            WindowY: 120,
            WindowWidth: 1000,
            WindowHeight: 700);

        var plan = MainWindowPlacement.Resolve(
            preferences,
            new Size(1100, 720),
            [PrimaryWorkingArea, SecondaryWorkingArea]);

        Assert.That(plan.Position, Is.EqualTo(new PixelPoint(2100, 120)));
    }

    [Test]
    public void Capture_PersistsNormalBoundsAndMaximizedState()
    {
        var current = new UiPreferences(360, 12345, StartWebServerOnLaunch: false);
        var captured = MainWindowPlacement.Capture(
            current,
            new PixelPoint(40, 50),
            new Size(900, 700),
            WindowState.Maximized);

        Assert.That(captured.TreePaneWidth, Is.EqualTo(360));
        Assert.That(captured.Port, Is.EqualTo(12345));
        Assert.That(captured.StartWebServerOnLaunch, Is.False);
        Assert.That(captured.WindowX, Is.EqualTo(40));
        Assert.That(captured.WindowY, Is.EqualTo(50));
        Assert.That(captured.WindowWidth, Is.EqualTo(900));
        Assert.That(captured.WindowHeight, Is.EqualTo(700));
        Assert.That(captured.WindowMaximized, Is.True);
    }

    [Test]
    public void Capture_Minimized_DoesNotPersistMaximized()
    {
        var captured = MainWindowPlacement.Capture(
            UiPreferences.Empty,
            new PixelPoint(10, 20),
            new Size(1100, 720),
            WindowState.Minimized);

        Assert.That(captured.WindowMaximized, Is.False);
        Assert.That(captured.WindowWidth, Is.EqualTo(1100));
        Assert.That(captured.WindowHeight, Is.EqualTo(720));
    }
}
