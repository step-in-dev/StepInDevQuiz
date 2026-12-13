using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class MainWindowChromeTests
{
    [AvaloniaTest]
    public void SettingsFlyout_InSectionRail_ContainsExpectedItemsAndTogglesStartOnLaunch()
    {
        using var host = new EditorTestHost();
        var window = ShowMainWindow(host, 1100, 720);

        Assert.That(window.GetVisualDescendants().OfType<Menu>(), Is.Empty);

        var settingsButton = FindByName<Button>(window, "SettingsButton");
        settingsButton.Flyout!.ShowAt(settingsButton);
        Dispatcher.UIThread.RunJobs();

        var toggleItem = FindMenuItem(window, "Запускать веб-сервер при старте приложения");
        Assert.That(toggleItem.IsChecked, Is.True);
        Assert.That(FindMenuItem(window, "Настройки для новых тестов…").IsVisible, Is.True);
        Assert.That(FindMenuItem(window, "Шкалы отметок…").IsVisible, Is.True);
        Assert.That(
            FindMenuItem(window, "Настроить брандмауэр Windows…").IsVisible,
            Is.EqualTo(host.Shell.IsWindowsFirewallAvailable));

        ClickMenuItem(window, toggleItem);
        Assert.That(host.Shell.StartWebServerOnLaunch, Is.False);

        settingsButton.Flyout.ShowAt(settingsButton);
        Dispatcher.UIThread.RunJobs();
        Assert.That(
            FindMenuItem(window, "Запускать веб-сервер при старте приложения").IsChecked,
            Is.False);
    }

    [AvaloniaTest]
    public void ApplyChromeLayout_TogglesBrandSpacerAndOffScreenMargin()
    {
        using var host = new EditorTestHost();
        var window = ShowMainWindow(host, 1100, 720);

        var rootHost = FindByName<Panel>(window, "RootHost");
        var brandBadge = FindByName<Image>(window, "AppBrandBadge");
        var captionSpacer = FindByName<Border>(window, "CaptionButtonsSpacer");

        window.ApplyChromeLayout(isExtended: false, new Thickness(8));
        Assert.That(brandBadge.IsVisible, Is.False);
        Assert.That(captionSpacer.Width, Is.EqualTo(0));
        Assert.That(rootHost.Margin, Is.EqualTo(default(Thickness)));

        window.ApplyChromeLayout(isExtended: true, new Thickness(8));
        Assert.That(brandBadge.IsVisible, Is.True);
        Assert.That(captionSpacer.Width, Is.EqualTo(MainWindow.CaptionButtonsReserveWidth));
        Assert.That(rootHost.Margin, Is.EqualTo(new Thickness(8)));
    }

    [AvaloniaTest]
    public void WindowFrameBorder_AppliesPlatformModeActiveTintAndVisibilityMatrix()
    {
        Assert.That(
            MainWindow.ResolveFrameBorderMode(isLinux: true, isWindows: false, isWindows11OrLater: false),
            Is.EqualTo(MainWindow.WindowFrameBorderMode.FullFrame));
        Assert.That(
            MainWindow.ResolveFrameBorderMode(isLinux: false, isWindows: true, isWindows11OrLater: false),
            Is.EqualTo(MainWindow.WindowFrameBorderMode.TopEdgeOnly));
        Assert.That(
            MainWindow.ResolveFrameBorderMode(isLinux: false, isWindows: true, isWindows11OrLater: true),
            Is.EqualTo(MainWindow.WindowFrameBorderMode.None));
        Assert.That(
            MainWindow.ResolveFrameBorderMode(isLinux: false, isWindows: false, isWindows11OrLater: false),
            Is.EqualTo(MainWindow.WindowFrameBorderMode.None));

        using var host = new EditorTestHost();
        var window = ShowMainWindow(host, 1100, 720);

        var frameBorder = FindByName<Border>(window, "WindowFrameBorder");
        Assert.That(frameBorder.IsHitTestVisible, Is.False);
        Assert.That(frameBorder.BorderThickness, Is.EqualTo(new Thickness(1)));
        Assert.That(frameBorder.Background, Is.Null);
        Assert.That(frameBorder.CornerRadius, Is.EqualTo(default(CornerRadius)));

        var activeBrush = window.Resources["WindowFrameActiveBorderBrush"];
        var inactiveBrush = window.Resources["WindowFrameInactiveBorderBrush"];
        var windows10ActiveBrush = window.Resources["Windows10TopFrameActiveBorderBrush"];
        var windows10InactiveBrush = window.Resources["Windows10TopFrameInactiveBorderBrush"];
        Assert.That(inactiveBrush, Is.Not.SameAs(activeBrush));
        Assert.That(windows10InactiveBrush, Is.Not.SameAs(windows10ActiveBrush));
        Assert.That(
            ((SolidColorBrush)activeBrush!).Color,
            Is.EqualTo(Color.Parse("#8A96A6")));
        Assert.That(
            ((SolidColorBrush)inactiveBrush!).Color,
            Is.EqualTo(Color.Parse("#B8C0CC")));
        Assert.That(
            ((SolidColorBrush)windows10ActiveBrush!).Color,
            Is.EqualTo(Color.Parse("#707070")));
        Assert.That(
            ((SolidColorBrush)windows10InactiveBrush!).Color,
            Is.EqualTo(Color.Parse("#AAAAAA")));

        window.ApplyChromeLayout(
            isExtended: true, default, WindowState.Normal,
            MainWindow.WindowFrameBorderMode.FullFrame, isActive: true);
        Assert.That(frameBorder.IsVisible, Is.True);
        Assert.That(frameBorder.BorderThickness, Is.EqualTo(new Thickness(1)));
        Assert.That(frameBorder.BorderBrush, Is.SameAs(activeBrush));

        window.ApplyChromeLayout(
            isExtended: true, default, WindowState.Normal,
            MainWindow.WindowFrameBorderMode.FullFrame, isActive: false);
        Assert.That(frameBorder.IsVisible, Is.True);
        Assert.That(frameBorder.BorderThickness, Is.EqualTo(new Thickness(1)));
        Assert.That(frameBorder.BorderBrush, Is.SameAs(inactiveBrush));

        window.ApplyChromeLayout(
            isExtended: true, default, WindowState.Maximized, MainWindow.WindowFrameBorderMode.FullFrame);
        Assert.That(frameBorder.IsVisible, Is.False);

        window.ApplyChromeLayout(
            isExtended: true, default, WindowState.FullScreen, MainWindow.WindowFrameBorderMode.FullFrame);
        Assert.That(frameBorder.IsVisible, Is.False);

        window.ApplyChromeLayout(
            isExtended: false, default, WindowState.Normal, MainWindow.WindowFrameBorderMode.FullFrame);
        Assert.That(frameBorder.IsVisible, Is.False);

        window.ApplyChromeLayout(
            isExtended: true, default, WindowState.Normal,
            MainWindow.WindowFrameBorderMode.TopEdgeOnly, isActive: true, renderScaling: 1.0);
        Assert.That(frameBorder.IsVisible, Is.True);
        Assert.That(frameBorder.BorderThickness, Is.EqualTo(new Thickness(0, 1, 0, 0)));
        Assert.That(frameBorder.BorderBrush, Is.SameAs(windows10ActiveBrush));

        window.ApplyChromeLayout(
            isExtended: true, default, WindowState.Normal,
            MainWindow.WindowFrameBorderMode.TopEdgeOnly, isActive: false, renderScaling: 1.5);
        Assert.That(frameBorder.IsVisible, Is.True);
        Assert.That(frameBorder.BorderThickness, Is.EqualTo(new Thickness(0, 1.0 / 1.5, 0, 0)));
        Assert.That(frameBorder.BorderBrush, Is.SameAs(windows10InactiveBrush));

        window.ApplyChromeLayout(
            isExtended: true, default, WindowState.Maximized, MainWindow.WindowFrameBorderMode.TopEdgeOnly);
        Assert.That(frameBorder.IsVisible, Is.False);

        window.ApplyChromeLayout(
            isExtended: true, default, WindowState.FullScreen, MainWindow.WindowFrameBorderMode.TopEdgeOnly);
        Assert.That(frameBorder.IsVisible, Is.False);

        window.ApplyChromeLayout(
            isExtended: false, default, WindowState.Normal, MainWindow.WindowFrameBorderMode.TopEdgeOnly);
        Assert.That(frameBorder.IsVisible, Is.False);

        window.ApplyChromeLayout(
            isExtended: true, default, WindowState.Normal, MainWindow.WindowFrameBorderMode.None);
        Assert.That(frameBorder.IsVisible, Is.False);
    }

    [AvaloniaTest]
    public void HeaderBar_AtMinWindowWidthWithServerRunningAndExtendedChrome_FitsWithoutClipping()
    {
        using var host = new EditorTestHost();
        host.Shell.Urls.Clear();
        host.Shell.Urls.Add("http://192.168.1.42:38471");
        host.Shell.SelectedUrl = "http://192.168.1.42:38471";
        host.Shell.IsServerRunning = true;

        var window = ShowMainWindow(host, UiPreferences.MinWindowWidth, 600);
        window.ApplyChromeLayout(isExtended: true, default);
        Dispatcher.UIThread.RunJobs();

        var urlComboBox = FindByName<ComboBox>(window, "UrlComboBox");
        var copyButton = FindByName<Button>(window, "CopyUrlButton");
        var openButton = FindByName<Button>(window, "OpenUrlButton");
        var dragRegion = FindByName<Border>(window, "DragRegion");
        var captionSpacer = FindByName<Border>(window, "CaptionButtonsSpacer");

        Assert.That(urlComboBox.Bounds.Width, Is.GreaterThanOrEqualTo(170));
        AssertFitsInWindow(window, urlComboBox);
        AssertFitsInWindow(window, copyButton);
        AssertFitsInWindow(window, openButton);
        AssertFitsInWindow(window, dragRegion);
        AssertFitsInWindow(window, captionSpacer);
    }

    [AvaloniaTest]
    public void MainWindow_DrawnDecorations_OmitsFullScreenAndZeroesShadowInset()
    {
        using var host = new EditorTestHost();
        var window = ShowMainWindow(host, 1100, 720);

        Assert.That(
            WindowDrawnDecorations.GetTitleBarDecorations(window),
            Is.EqualTo(TitleBarDecorations.MinimizeButton | TitleBarDecorations.MaximizeButton | TitleBarDecorations.CloseButton));

        var theme = window.WindowDecorationsTheme;
        Assert.That(theme, Is.Not.Null);
        var shadowSetter = theme!.Setters
            .OfType<Setter>()
            .SingleOrDefault(setter => setter.Property == WindowDrawnDecorations.DefaultShadowThicknessProperty);
        Assert.That(shadowSetter?.Value, Is.EqualTo(default(Thickness)));

        var frameSetter = theme.Setters
            .OfType<Setter>()
            .SingleOrDefault(setter => setter.Property == WindowDrawnDecorations.DefaultFrameThicknessProperty);
        Assert.That(frameSetter?.Value, Is.EqualTo(new Thickness(6, 4, 6, 6)));

        var brandBadge = FindByName<Image>(window, "AppBrandBadge");
        Assert.That(brandBadge.Width, Is.EqualTo(30));
        Assert.That(brandBadge.Height, Is.EqualTo(30));

        Assert.That(window.Resources["CaptionButtonHeight"], Is.EqualTo(window.ExtendClientAreaTitleBarHeightHint));
    }

    [AvaloniaTest]
    public void HeaderBar_DoubleClickToggleAndInteractiveHitFilter_WorkAsExpected()
    {
        using var host = new EditorTestHost();
        host.Shell.IsServerRunning = true;
        var window = ShowMainWindow(host, 1100, 720);

        Assert.That(window.IsInteractiveHeaderSource(FindByName<Border>(window, "HeaderBar")), Is.False);
        Assert.That(window.IsInteractiveHeaderSource(FindByName<Grid>(window, "HeaderGrid")), Is.False);
        Assert.That(window.IsInteractiveHeaderSource(FindByName<Border>(window, "DragRegion")), Is.False);
        Assert.That(window.IsInteractiveHeaderSource(FindByName<ComboBox>(window, "UrlComboBox")), Is.True);
        Assert.That(window.IsInteractiveHeaderSource(FindByName<Button>(window, "CopyUrlButton")), Is.True);
        Assert.That(window.IsInteractiveHeaderSource(FindByName<Button>(window, "OpenUrlButton")), Is.True);

        Assert.That(window.WindowState, Is.EqualTo(WindowState.Normal));
        window.ToggleMaximizeState();
        Assert.That(window.WindowState, Is.EqualTo(WindowState.Maximized));
        window.ToggleMaximizeState();
        Assert.That(window.WindowState, Is.EqualTo(WindowState.Normal));
    }

    [AvaloniaTest]
    public void SaveStatusPill_IsLeftAlignedNextToOpenUrlButtonWhenServerRunning_AndNextToPortWhenStopped()
    {
        using var host = new EditorTestHost();
        host.Shell.Urls.Clear();
        host.Shell.Urls.Add("http://192.168.1.42:38471");
        host.Shell.SelectedUrl = "http://192.168.1.42:38471";
        host.Shell.IsServerRunning = true;
        host.Shell.BeginSaving();

        var window = ShowMainWindow(host, 1100, 720);
        window.ApplyChromeLayout(isExtended: true, default);
        Dispatcher.UIThread.RunJobs();

        var openButton = FindByName<Button>(window, "OpenUrlButton");
        var saveStatusPill = FindByName<Border>(window, "SaveStatusPill");
        Assert.That(saveStatusPill.HorizontalAlignment, Is.EqualTo(HorizontalAlignment.Left));

        var openRight = openButton.TranslatePoint(new Point(openButton.Bounds.Width, 0), window)!.Value.X;
        var pillLeft = saveStatusPill.TranslatePoint(default, window)!.Value.X;
        Assert.That(pillLeft - openRight, Is.InRange(4, 16));
        Assert.That(saveStatusPill.Bounds.Width, Is.GreaterThanOrEqualTo(75));
        AssertFitsInWindow(window, saveStatusPill);

        host.Shell.IsServerRunning = false;
        Dispatcher.UIThread.RunJobs();

        var headerGrid = FindByName<Grid>(window, "HeaderGrid");
        var portBox = FindByName<NumericUpDown>(window, "PortNumericUpDown");
        var portRight = portBox.TranslatePoint(new Point(portBox.Bounds.Width, 0), window)!.Value.X;
        var stoppedPillLeft = saveStatusPill.TranslatePoint(default, window)!.Value.X;
        Assert.That(headerGrid.ColumnDefinitions[3].ActualWidth, Is.EqualTo(0));
        Assert.That(stoppedPillLeft - portRight, Is.InRange(4, 16));
    }

    [AvaloniaTest]
    public void PortInput_IsHiddenWhenServerRunning_AndVisibleWhenStopped()
    {
        using var host = new EditorTestHost();
        var window = ShowMainWindow(host, 1100, 720);

        var portLabel = FindByName<TextBlock>(window, "PortLabel");
        var portBox = FindByName<NumericUpDown>(window, "PortNumericUpDown");

        Assert.That(portLabel.IsVisible, Is.True);
        Assert.That(portBox.IsVisible, Is.True);

        host.Shell.IsServerRunning = true;
        Dispatcher.UIThread.RunJobs();
        Assert.That(portLabel.IsVisible, Is.False);
        Assert.That(portBox.IsVisible, Is.False);

        host.Shell.IsServerRunning = false;
        Dispatcher.UIThread.RunJobs();
        Assert.That(portLabel.IsVisible, Is.True);
        Assert.That(portBox.IsVisible, Is.True);
    }

    [AvaloniaTest]
    public async Task AppVersionText_IsVisibleBelowSettingsCardAndFitsAtMinWindowSize()
    {
        using var host = new EditorTestHost();
        var window = ShowMainWindow(host, UiPreferences.MinWindowWidth, UiPreferences.MinWindowHeight);

        var settingsButton = FindByName<Button>(window, "SettingsButton");
        var versionText = FindByName<TextBlock>(window, "AppVersionText");

        Assert.That(versionText.IsVisible, Is.True);
        Assert.That(versionText.Text, Is.EqualTo(host.Shell.AppVersionText));
        Assert.That(versionText.Bounds.Height, Is.GreaterThan(0));

        var settingsBottom = settingsButton.TranslatePoint(new Point(0, settingsButton.Bounds.Height), window)!.Value.Y;
        var versionTop = versionText.TranslatePoint(default, window)!.Value.Y;
        var versionBottom = versionText.TranslatePoint(new Point(0, versionText.Bounds.Height), window)!.Value.Y;

        Assert.That(versionTop, Is.GreaterThan(settingsBottom));
        Assert.That(versionBottom, Is.LessThanOrEqualTo(window.ClientSize.Height + 0.01));
        AssertFitsInWindow(window, versionText);

        await host.Shell.ShowCrosswordsSectionCommand.ExecuteAsync(null);
        host.Shell.IsServerRunning = true;
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Shell.SelectedSection, Is.EqualTo(WorkspaceSection.Crosswords));
        Assert.That(versionText.IsVisible, Is.True);
    }

    private static MainWindow ShowMainWindow(EditorTestHost host, double width, double height) =>
        MainWindowTestHelpers.ShowIsolatedMainWindow(host, width, height);

    private static T FindByName<T>(Window window, string name) where T : Control =>
        window.FindControl<T>(name)
        ?? throw new AssertionException($"Control «{name}» should exist in MainWindow.");

    private static MenuItem FindMenuItem(Window window, string header) =>
        window.GetVisualDescendants()
            .OfType<MenuItem>()
            .FirstOrDefault(item => item.Header?.ToString() == header)
        ?? throw new AssertionException($"Menu item «{header}» should be in the open flyout.");

    private static void ClickMenuItem(Window window, MenuItem item)
    {
        var center = new Point(Math.Max(item.Bounds.Width / 2, 8), Math.Max(item.Bounds.Height / 2, 8));
        var clickInWindow = item.TranslatePoint(center, window)
            ?? throw new AssertionException("Click point should map onto the window.");
        window.MouseMove(clickInWindow);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void AssertFitsInWindow(Window window, Control control)
    {
        Assert.That(control.Bounds.Width, Is.GreaterThan(0), () => $"{control.Name} should have positive width.");
        var topRight = control.TranslatePoint(new Point(control.Bounds.Width, 0), window)
            ?? throw new AssertionException($"{control.Name} should map onto the window.");
        Assert.That(
            topRight.X,
            Is.LessThanOrEqualTo(window.ClientSize.Width + 0.01),
            () => $"{control.Name} should fit inside the window width.");
    }
}
