using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class LibraryTreeDragDropTests
{
    [AvaloniaTest]
    public async Task QuizTree_DragNestedItemToEmptyWhitespaceBelowTree_MovesToRoot()
    {
        var folderId = Guid.NewGuid();
        var nested = QuizContentFixtures.EmptyQuiz("Алгебра");
        using var host = new EditorTestHost(nested);
        host.Folders.Seed(new QuizFolderSummary(folderId, "Геометрия", DateTimeOffset.UtcNow));
        host.QuizService.Seed(nested, folderId);
        await host.Workspace.LoadAsync();
        var window = ShowQuizWorkspace(host);
        var treeView = window.GetVisualDescendants().OfType<LibraryTreeView>().Single();
        var item = FindItem(host.Workspace, nested.Id);

        treeView.BeginActiveDrag(item);
        Dispatcher.UIThread.RunJobs();
        Assert.That(treeView.CustomRootWhitespaceDropZone.IsVisible, Is.True);
        Assert.That(treeView.CustomRootWhitespaceDropZone.Bounds.Height, Is.GreaterThan(8));
        var transfer = Transfer(treeView, nested.Id);
        var whitespacePoint = CenterOnWindow(window, treeView.CustomRootWhitespaceDropZone);
        Hover(window, whitespacePoint, transfer);
        Assert.That(treeView.DragTooltipOverlay.IsTooltipVisible, Is.True);
        Assert.That(DragSubtitle(treeView), Is.EqualTo("Переместить в корень"));
        window.DragDrop(whitespacePoint, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Move);
        await WaitForFolder(host, nested.Id, folderId: null);
        Assert.That(host.QuizService.GetFolderId(nested.Id), Is.Null);
    }

    [AvaloniaTest]
    public async Task QuizTree_DragOverRowGap_KeepsLastFolderTargetAndMovesItem()
    {
        var folderId = Guid.NewGuid();
        var root = QuizContentFixtures.EmptyQuiz("Алгебра");
        using var host = new EditorTestHost(root);
        host.Folders.Seed(new QuizFolderSummary(folderId, "Геометрия", DateTimeOffset.UtcNow));
        await host.Workspace.LoadAsync();
        var window = ShowQuizWorkspace(host);
        var treeView = window.GetVisualDescendants().OfType<LibraryTreeView>().Single();
        var item = FindItem(host.Workspace, root.Id);

        treeView.BeginActiveDrag(item);
        Dispatcher.UIThread.RunJobs();
        var transfer = Transfer(treeView, root.Id);
        Hover(window, CenterOnWindow(window, FindRow(window, "Геометрия")), transfer);
        Assert.That(DragSubtitle(treeView), Is.EqualTo("Переместить в «Геометрия»"));

        var folderRow = FindRow(window, "Геометрия");
        var gapPoint = folderRow.TranslatePoint(
            new Point(folderRow.Bounds.Width / 2, folderRow.Bounds.Height + 1),
            window) ?? throw new AssertionException("Папка должна быть на окне.");
        Hover(window, gapPoint, transfer);
        Assert.That(treeView.DragTooltipOverlay.IsTooltipVisible, Is.True);
        Assert.That(DragSubtitle(treeView), Is.EqualTo("Переместить в «Геометрия»"));
        window.DragDrop(gapPoint, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Move);
        await WaitForFolder(host, root.Id, folderId);
        Assert.That(host.QuizService.GetFolderId(root.Id), Is.EqualTo(folderId));
    }

    [AvaloniaTest]
    public async Task QuizTree_DragOverSearchAndHeaderChrome_IsRejectedWithHiddenTooltip()
    {
        var folderId = Guid.NewGuid();
        var nested = QuizContentFixtures.EmptyQuiz("Алгебра");
        using var host = new EditorTestHost(nested);
        host.Folders.Seed(new QuizFolderSummary(folderId, "Геометрия", DateTimeOffset.UtcNow));
        host.QuizService.Seed(nested, folderId);
        await host.Workspace.LoadAsync();
        var window = ShowQuizWorkspace(host);
        var treeView = window.GetVisualDescendants().OfType<LibraryTreeView>().Single();
        var item = FindItem(host.Workspace, nested.Id);

        treeView.BeginActiveDrag(item);
        Dispatcher.UIThread.RunJobs();
        Hover(window, CenterOnWindow(window, FindRow(window, "Геометрия")), Transfer(treeView, nested.Id));
        AssertRejectedNonDrop(window, treeView, host, nested.Id, folderId, CenterOnWindow(window, treeView.SearchChrome));
        AssertRejectedNonDrop(
            window, treeView, host, nested.Id, folderId, CenterOnWindow(window, treeView.CustomSectionHeader));
    }

    [AvaloniaTest]
    public async Task QuizTree_DragInDateGroupedSort_DoesNotShowTooltipOrMove()
    {
        var folderId = Guid.NewGuid();
        var nested = QuizContentFixtures.EmptyQuiz("Алгебра");
        using var host = new EditorTestHost(nested);
        host.Folders.Seed(new QuizFolderSummary(folderId, "Геометрия", DateTimeOffset.UtcNow));
        host.QuizService.Seed(nested, folderId);
        await host.Workspace.LoadAsync();
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        var window = ShowQuizWorkspace(host);
        var treeView = window.GetVisualDescendants().OfType<LibraryTreeView>().Single();
        var item = FindItem(host.Workspace, nested.Id);

        Assert.That(host.Workspace.ShowsDateGroups, Is.True);
        treeView.BeginActiveDrag(item);
        Dispatcher.UIThread.RunJobs();
        var transfer = Transfer(treeView, nested.Id);
        var treePoint = CenterOnWindow(window, treeView.LibraryTree);
        Hover(window, treePoint, transfer);
        Assert.That(treeView.DragTooltipOverlay.IsTooltipVisible, Is.False);
        window.DragDrop(treePoint, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Move);
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.QuizService.GetFolderId(nested.Id), Is.EqualTo(folderId));
    }

    private static Window ShowQuizWorkspace(EditorTestHost host)
    {
        var window = new Window
        {
            Width = 960,
            Height = 560,
            Content = new QuizWorkspaceView { DataContext = host.Workspace }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static LibraryItemNodeViewModel FindItem(LibraryWorkspaceViewModel workspace, Guid id) =>
        workspace.TreeRoots.SelectMany(root => root switch
        {
            ILibraryGroupNode group => group.Items,
            LibraryItemNodeViewModel item => [item],
            _ => []
        }).Single(item => item.Id == id);

    private static DataTransfer Transfer(LibraryTreeView treeView, Guid id)
    {
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.Create(treeView.ItemIdFormat, id.ToString("N")));
        return transfer;
    }

    private static string? DragSubtitle(LibraryTreeView treeView) =>
        treeView.GetVisualDescendants()
            .OfType<TextBlock>()
            .FirstOrDefault(block => block.Name == "SubtitleBlock")
            ?.Text;

    private static void Hover(Window window, Point point, DataTransfer transfer)
    {
        window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.DragOver, transfer, DragDropEffects.Move);
        Dispatcher.UIThread.RunJobs();
    }

    private static void AssertRejectedNonDrop(
        Window window,
        LibraryTreeView treeView,
        EditorTestHost host,
        Guid quizId,
        Guid folderId,
        Point point)
    {
        Hover(window, point, Transfer(treeView, quizId));
        Assert.That(treeView.DragTooltipOverlay.IsTooltipVisible, Is.False);
        window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.Drop, Transfer(treeView, quizId), DragDropEffects.Move);
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.QuizService.GetFolderId(quizId), Is.EqualTo(folderId));
    }

    private static Border FindRow(Window window, string title)
    {
        var item = window.GetVisualDescendants()
            .OfType<TreeViewItem>()
            .First(node => node.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == title)
                && node.GetVisualDescendants().OfType<TreeViewItem>()
                    .All(child => !child.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == title)));
        return item.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_LayoutRoot");
    }

    private static Point CenterOnWindow(Window window, Visual visual)
    {
        var center = new Point(Math.Max(visual.Bounds.Width / 2, 8), Math.Max(visual.Bounds.Height / 2, 8));
        return visual.TranslatePoint(center, window)
            ?? throw new AssertionException("Строка списка должна быть на окне.");
    }

    private static async Task WaitForFolder(EditorTestHost host, Guid quizId, Guid? folderId)
    {
        for (var i = 0; i < 40; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (host.QuizService.GetFolderId(quizId) == folderId)
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("Тест не переместился в папку.");
    }
}
