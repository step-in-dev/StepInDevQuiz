using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class LibraryTreeFolderDoubleClickTests
{
    [AvaloniaTest]
    public void DoubleClick_OnSelectionTopEdge_TogglesExpanded()
    {
        using var host = new EditorTestHost();
        var (window, folder, layoutRoot, label) = ShowTree(host);
        var labelInRoot = label.TranslatePoint(new Point(label.Bounds.Width / 2, 0), layoutRoot)
            ?? throw new AssertionException("Folder label should be in the row.");

        DoubleClick(window, layoutRoot, new Point(labelInRoot.X, 1));

        Assert.That(folder.IsExpanded, Is.False);
        Screenshot.Capture(window, "library-tree-folder-row-double-click");
    }

    [AvaloniaTest]
    public void DoubleClick_OnSelectionLeftEdge_TogglesExpanded()
    {
        using var host = new EditorTestHost();
        var (window, folder, layoutRoot, _) = ShowTree(host);

        DoubleClick(window, layoutRoot, new Point(2, 1));

        Assert.That(folder.IsExpanded, Is.False);
    }

    [AvaloniaTest]
    public void DoubleClick_OnNestedItem_DoesNotToggleFolder()
    {
        using var host = new EditorTestHost();
        var (window, folder, _, _) = ShowTree(host);
        var nestedTitle = folder.Items[0].DisplayTitle;
        var nestedItem = window.GetVisualDescendants()
            .OfType<TreeViewItem>()
            .First(item => item.DataContext is LibraryItemNodeViewModel node && node.DisplayTitle == nestedTitle);
        var nestedRoot = nestedItem.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Name == "PART_LayoutRoot");

        DoubleClick(window, nestedRoot, new Point(nestedRoot.Bounds.Width / 2, 1));

        Assert.That(folder.IsExpanded, Is.True);
    }

    private static (Window Window, LibraryFolderNodeViewModel Folder, Border LayoutRoot, TextBlock Label)
        ShowTree(EditorTestHost host)
    {
        QuizTreeTrimmedToolTipTests.SeedTree(host.Workspace);
        var folder = host.Workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single();
        Assert.That(folder.IsExpanded, Is.True);

        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new QuizWorkspaceView { DataContext = host.Workspace },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var folderItem = window.GetVisualDescendants()
            .OfType<TreeViewItem>()
            .First(item => ReferenceEquals(item.DataContext, folder));
        var layoutRoot = folderItem.GetVisualDescendants()
            .OfType<Border>()
            .First(border => border.Name == "PART_LayoutRoot");
        var label = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(block => block.Text == folder.Name);
        return (window, folder, layoutRoot, label);
    }

    private static void DoubleClick(Window window, Visual row, Point clickInRow)
    {
        var clickInWindow = row.TranslatePoint(clickInRow, window)
            ?? throw new AssertionException("Click point should map onto the window.");
        window.MouseMove(clickInWindow);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
