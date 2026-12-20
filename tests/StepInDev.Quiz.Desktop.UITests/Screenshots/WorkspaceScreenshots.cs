using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

/// <summary>
/// Visual evidence for desktop UI changes. Run with <c>STEPINDEV_SCREENSHOT_DIR</c> set to get PNGs;
/// add or adjust a scenario for the screen you changed.
/// </summary>
[TestFixture]
public sealed class WorkspaceScreenshots
{
    [AvaloniaTest]
    public void Shell_SaveStatusOnServerToolbar()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Сохранение в панели сервера", prompt: "Проверка индикатора"));
        host.Shell.BeginSaving();
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        Assert.That(host.Shell.SaveStatusText, Is.EqualTo("Сохранение…"));
        Assert.That(host.Shell.IsSaveStatusHidden, Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "shell-save-status-saving"));

        host.Shell.MarkSaveFailed(new InvalidOperationException("Не удалось сохранить тест."));
        Assert.That(host.Shell.SaveStatusText, Is.EqualTo("Не сохранено"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "shell-save-status-failed"));

        host.Shell.Urls.Clear();
        host.Shell.Urls.Add("http://192.168.1.42:38471");
        host.Shell.SelectedUrl = "http://192.168.1.42:38471";
        host.Shell.IsServerRunning = true;
        host.Shell.BeginSaving();
        window.ApplyChromeLayout(isExtended: true, default);
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "shell-save-status-running-saving"));
    }

    [AvaloniaTest]
    public void Shell_CompactHeaderAndSettingsMenu()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "Компактный заголовок", prompt: "Проверка компоновки"));
        host.Shell.Urls.Clear();
        host.Shell.Urls.Add("http://192.168.1.42:38471");
        host.Shell.SelectedUrl = "http://192.168.1.42:38471";
        host.Shell.IsServerRunning = true;

        var narrowWindow = MainWindowTestHelpers.ShowIsolatedMainWindow(host, UiPreferences.MinWindowWidth, 600);
        narrowWindow.ApplyChromeLayout(isExtended: true, default);
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotThrow(() => Screenshot.Capture(narrowWindow, "shell-compact-header-extended-900"));

        narrowWindow.ApplyChromeLayout(
            isExtended: true, default, WindowState.Normal,
            MainWindow.WindowFrameBorderMode.FullFrame, isActive: false);
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotThrow(() => Screenshot.Capture(narrowWindow, "shell-window-frame-inactive"));

        narrowWindow.ApplyChromeLayout(
            isExtended: true, default, WindowState.Normal,
            MainWindow.WindowFrameBorderMode.TopEdgeOnly, isActive: true, renderScaling: 1.0);
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotThrow(() => Screenshot.Capture(narrowWindow, "shell-window-frame-win10-top"));

        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        window.ApplyChromeLayout(isExtended: true, default);
        Dispatcher.UIThread.RunJobs();
        var settingsButton = window.FindControl<Button>("SettingsButton")
            ?? throw new AssertionException("SettingsButton should exist.");
        settingsButton.Flyout!.ShowAt(settingsButton);
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "shell-settings-flyout"));
    }

    [AvaloniaTest]
    public void Workspace_ToolbarQuietIcons()
    {
        using var host = new EditorTestHost();
        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new QuizWorkspaceView { DataContext = host.Workspace },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "workspace-toolbar-quiet-icons"));
    }

    [AvaloniaTest]
    public void Workspace_TreePaneSplitter()
    {
        using var host = new EditorTestHost();
        var window = new Window
        {
            Width = 960,
            Height = 640,
            Content = new QuizWorkspaceView { DataContext = host.Workspace },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "workspace-tree-pane-splitter"));
    }

    [AvaloniaTest]
    public async Task Workspace_SharedTreePaneWidthAcrossSections()
    {
        using var host = new EditorTestHost();
        await host.Shell.QuizWorkspace.LoadAsync();
        host.Shell.TreePaneWidth = 410;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        Assert.That(TreePaneColumnWidth(window), Is.EqualTo(410).Within(1));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "workspace-shared-tree-pane-quizzes"));

        await host.Shell.SelectSectionAsync(WorkspaceSection.Crosswords);
        Dispatcher.UIThread.RunJobs();
        Assert.That(TreePaneColumnWidth(window), Is.EqualTo(410).Within(1));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "workspace-shared-tree-pane-crosswords"));

        await host.Shell.SelectSectionAsync(WorkspaceSection.Typing);
        Dispatcher.UIThread.RunJobs();
        Assert.That(TreePaneColumnWidth(window), Is.EqualTo(410).Within(1));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "workspace-shared-tree-pane-typing"));
    }

    [AvaloniaTest]
    public void Workspace_TreeLongNamesEllipsis()
    {
        using var host = new EditorTestHost();
        QuizTreeTrimmedToolTipTests.SeedTree(host.Workspace);

        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new QuizWorkspaceView { DataContext = host.Workspace },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotThrow(() => Screenshot.Capture(window, "workspace-tree-long-names-ellipsis"));
    }

    private static double TreePaneColumnWidth(Window window)
    {
        var splitter = window.GetVisualDescendants()
            .OfType<GridSplitter>()
            .First(control => control.IsEffectivelyVisible);
        return ((Grid)splitter.Parent!).ColumnDefinitions[0].ActualWidth;
    }
}
