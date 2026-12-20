using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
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

    private static void ResizeTreePane(Window window, double width)
    {
        FindSplitGrid(window).ColumnDefinitions[0].Width = new GridLength(width);
        Dispatcher.UIThread.RunJobs();
    }

    private static Grid FindSplitGrid(Window window)
    {
        var splitter = window.GetVisualDescendants()
            .OfType<GridSplitter>()
            .First(control => control.IsEffectivelyVisible);
        return (Grid)splitter.Parent!;
    }
}
