using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class TreePaneWidthSyncUiTests
{
    [AvaloniaTest]
    public async Task ResizingTreePane_SynchronizesActualColumnWidthAcrossAllThreeSections()
    {
        using var host = new EditorTestHost();
        await host.Shell.QuizWorkspace.LoadAsync();
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        ResizeTreePane(window, 410);
        Assert.That(host.Shell.TreePaneWidth, Is.EqualTo(410));
        Assert.That(FindSplitGrid(window).ColumnDefinitions[0].ActualWidth, Is.EqualTo(410).Within(1));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "tree-pane-sync-quizzes-410"));

        await host.Shell.SelectSectionAsync(WorkspaceSection.Crosswords);
        Dispatcher.UIThread.RunJobs();
        Assert.That(window.GetVisualDescendants().OfType<CrosswordWorkspaceView>().Any(), Is.True);
        Assert.That(FindSplitGrid(window).ColumnDefinitions[0].ActualWidth, Is.EqualTo(410).Within(1));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "tree-pane-sync-crosswords-410"));

        await host.Shell.SelectSectionAsync(WorkspaceSection.Typing);
        Dispatcher.UIThread.RunJobs();
        Assert.That(window.GetVisualDescendants().OfType<TypingWorkspaceView>().Any(), Is.True);
        Assert.That(FindSplitGrid(window).ColumnDefinitions[0].ActualWidth, Is.EqualTo(410).Within(1));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "tree-pane-sync-typing-410"));

        ResizeTreePane(window, 330);
        Assert.That(host.Shell.TreePaneWidth, Is.EqualTo(330));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "tree-pane-sync-typing-330"));

        await host.Shell.SelectSectionAsync(WorkspaceSection.Quizzes);
        Dispatcher.UIThread.RunJobs();
        Assert.That(window.GetVisualDescendants().OfType<QuizWorkspaceView>().Any(), Is.True);
        Assert.That(FindSplitGrid(window).ColumnDefinitions[0].ActualWidth, Is.EqualTo(330).Within(1));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "tree-pane-sync-quizzes-330"));
    }

    [AvaloniaTest]
    public async Task ShowingWindowBeforeLoad_AppliesSavedTreePaneWidth()
    {
        using var host = new EditorTestHost();
        await host.UiPreferences.Save(UiPreferences.Empty with { TreePaneWidth = 360 });
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        await host.Shell.QuizWorkspace.LoadAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Shell.TreePaneWidth, Is.EqualTo(360));
        Assert.That(FindSplitGrid(window).ColumnDefinitions[0].ActualWidth, Is.EqualTo(360).Within(1));
    }

    [AvaloniaTest]
    public async Task ShowingWindowAfterLoad_AppliesSavedAttemptsNameColumnWidth()
    {
        using var host = new EditorTestHost();
        await host.UiPreferences.Save(UiPreferences.Empty with { AttemptsNameColumnWidth = 260 });
        await host.Shell.QuizWorkspace.LoadAsync();
        await host.Shell.QuizWorkspace.SelectQuizAsync(host.Seed.Id);
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        host.Shell.QuizWorkspace.IsResultsTabSelected = true;
        var panel = host.Shell.QuizWorkspace.AttemptsPanel;
        Dispatcher.UIThread.RunJobs();
        UiPump.Until(
            () => panel.EmptyMessage != "Выберите тест.",
            TimeSpan.FromSeconds(2));
        panel.ShowResultsChrome = true;
        panel.HasAttempts = true;
        panel.Dispose();
        Dispatcher.UIThread.RunJobs();

        Assert.That(panel.NameColumnWidth, Is.EqualTo(260));
        Assert.That(FindNameColumnGrid(window).ColumnDefinitions[0].ActualWidth, Is.EqualTo(260).Within(1));
    }

    [AvaloniaTest]
    public async Task DraggingTreePaneSplitter_UpdatesSharedWidth()
    {
        using var host = new EditorTestHost();
        await host.Shell.QuizWorkspace.LoadAsync();
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var splitter = FindSplitter(window);
        var start = splitter.TranslatePoint(
            new Point(splitter.Bounds.Width / 2, splitter.Bounds.Height / 2),
            window) ?? throw new AssertionException("Splitter should be on the window.");
        var end = start + new Vector(80, 0);

        window.MouseMove(start);
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(end);
        window.MouseUp(end, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Shell.TreePaneWidth, Is.GreaterThan(UiPreferences.DefaultTreePaneWidth + 40));
        Assert.That(
            FindSplitGrid(window).ColumnDefinitions[0].ActualWidth,
            Is.EqualTo(host.Shell.TreePaneWidth).Within(1));
    }

    private static void ResizeTreePane(Window window, double width)
    {
        FindSplitGrid(window).ColumnDefinitions[0].Width = new GridLength(width);
        Dispatcher.UIThread.RunJobs();
    }

    private static Grid FindSplitGrid(Window window) => (Grid)FindSplitter(window).Parent!;

    private static GridSplitter FindSplitter(Window window) =>
        window.GetVisualDescendants()
            .OfType<GridSplitter>()
            .First(control => control.IsEffectivelyVisible);

    private static Grid FindNameColumnGrid(Window window) =>
        (Grid)window.GetVisualDescendants()
            .OfType<GridSplitter>()
            .First(control =>
                control.IsEffectivelyVisible
                && ToolTip.GetTip(control) as string == "Перетащите, чтобы изменить ширину колонки")
            .Parent!;
}
