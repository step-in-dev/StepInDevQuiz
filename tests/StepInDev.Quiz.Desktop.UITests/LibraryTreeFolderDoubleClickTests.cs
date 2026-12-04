using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.TestSupport;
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
    public void SingleClick_NearChevronCorner_TogglesExpanded()
    {
        using var host = new EditorTestHost();
        var (window, folder, layoutRoot, _) = ShowTree(host);
        var chevron = ChevronButton(layoutRoot);
        Assert.That(chevron.Bounds.Width, Is.GreaterThan(12), "Chevron hit box should be wider than the glyph.");
        Assert.That(chevron.Bounds.Height, Is.GreaterThan(12), "Chevron hit box should fill the row.");

        Click(window, chevron, new Point(2, 2));
        Assert.That(folder.IsExpanded, Is.False);

        Click(window, chevron, new Point(chevron.Bounds.Width - 2, chevron.Bounds.Height - 2));
        Assert.That(folder.IsExpanded, Is.True);
        Screenshot.Capture(window, "library-tree-chevron-gutter-click");
    }

    [AvaloniaTest]
    public void ChevronGlyphs_ShareTheSameCenterWhenToggled()
    {
        using var host = new EditorTestHost();
        var (window, folder, layoutRoot, _) = ShowTree(host);
        var chevron = ChevronButton(layoutRoot);
        var expandedPath = GlyphPath(chevron);
        Assert.That(GlyphSlot(expandedPath).Bounds.Size, Is.EqualTo(new Size(12, 12)));
        var expanded = GlyphCenter(expandedPath, layoutRoot);

        Click(window, chevron, new Point(2, 2));
        Assert.That(folder.IsExpanded, Is.False);

        var collapsedPath = GlyphPath(chevron);
        Assert.That(GlyphSlot(collapsedPath).Bounds.Size, Is.EqualTo(new Size(12, 12)));
        var collapsed = GlyphCenter(collapsedPath, layoutRoot);
        Assert.That(collapsed.X, Is.EqualTo(expanded.X).Within(1));
        Assert.That(collapsed.Y, Is.EqualTo(expanded.Y).Within(1));
        Screenshot.Capture(window, "library-tree-chevron-collapsed");
    }

    [AvaloniaTest]
    public void ChevronGutter_KeepsFolderAndItemLabelsAligned()
    {
        using var host = new EditorTestHost();
        var (window, _, _, label) = ShowTree(host);
        var quiz = host.Workspace.TreeRoots.OfType<LibraryItemNodeViewModel>().First();
        var quizLabel = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(block => block.Text == quiz.DisplayTitle);

        var folderX = label.TranslatePoint(new Point(0, 0), window)?.X
            ?? throw new AssertionException("Folder label should map onto the window.");
        var quizX = quizLabel.TranslatePoint(new Point(0, 0), window)?.X
            ?? throw new AssertionException("Item label should map onto the window.");

        Assert.That(quizX, Is.EqualTo(folderX).Within(1));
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
        var clickInWindow = TranslateToWindow(window, row, clickInRow);
        window.MouseMove(clickInWindow);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(Window window, Visual row, Point clickInRow)
    {
        var clickInWindow = TranslateToWindow(window, row, clickInRow);
        window.MouseMove(clickInWindow);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static Point TranslateToWindow(Window window, Visual row, Point clickInRow) =>
        row.TranslatePoint(clickInRow, window)
        ?? throw new AssertionException("Click point should map onto the window.");

    private static ToggleButton ChevronButton(Visual layoutRoot) =>
        layoutRoot.GetVisualDescendants()
            .OfType<ToggleButton>()
            .First(button => button.Name == "PART_ExpandCollapseChevron");

    private static Avalonia.Controls.Shapes.Path GlyphPath(ToggleButton chevron) =>
        chevron.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().First();

    private static Control GlyphSlot(Avalonia.Controls.Shapes.Path path) =>
        path.GetVisualParent() as Control
        ?? throw new AssertionException("Chevron glyph should sit in a layout slot.");

    private static Point GlyphCenter(Avalonia.Controls.Shapes.Path path, Visual relativeTo) =>
        path.TranslatePoint(new Point(path.Bounds.Width / 2, path.Bounds.Height / 2), relativeTo)
        ?? throw new AssertionException("Chevron glyph should map onto the row.");
}
