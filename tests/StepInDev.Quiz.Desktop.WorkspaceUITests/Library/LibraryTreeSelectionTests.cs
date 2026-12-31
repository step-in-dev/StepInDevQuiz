using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class LibraryTreeSelectionTests
{
    private static readonly DateTimeOffset Day = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.FromHours(3));

    [AvaloniaTest]
    public async Task AttemptReorder_SameBucket_ViewModelSelectionMatchesTreeView()
    {
        var openedQuiz = QuizContentFixtures.EmptyQuiz("Открытый тест") with { UpdatedAt = Now.AddHours(-2) };
        var otherQuiz = QuizContentFixtures.EmptyQuiz("Урок 1") with { UpdatedAt = Now.AddHours(-1) };
        using var host = new EditorTestHost(openedQuiz);
        host.QuizService.Seed(otherQuiz, null);
        host.QuizService.SeedLastAttemptAt(openedQuiz.Id, Now.AddHours(-2));
        host.QuizService.SeedLastAttemptAt(otherQuiz.Id, Now.AddHours(-1));
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.LastAttemptNewest);
        var window = Show(host);
        var tree = window.GetVisualDescendants().OfType<TreeView>().First();
        var opened = host.Workspace.SelectedNode!;
        var other = FindItem(host.Workspace, "Урок 1");
        Assert.That(ParentBucket(host.Workspace, opened), Is.EqualTo(LibraryDateBucket.Today));
        Assert.That(ParentBucket(host.Workspace, other), Is.EqualTo(LibraryDateBucket.Today));
        tree.SelectedItems.Add(other);
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.Workspace.SelectedNodes, Has.Count.EqualTo(2));

        host.Workspace.SyncQuizLastAttemptAt(host.Editor.Id, Now);
        Dispatcher.UIThread.RunJobs();

        Assert.That(ParentBucket(host.Workspace, opened), Is.EqualTo(LibraryDateBucket.Today));
        Assert.That(host.Workspace.SelectedNode, Is.SameAs(opened));
        Assert.That(
            host.Workspace.SelectedNodes,
            Is.EquivalentTo(tree.SelectedItems.OfType<ViewModelBase>().ToList()));
        Assert.That(host.Workspace.SelectedNodes, Has.Count.EqualTo(2), "Same-bucket reorder keeps multi-selection.");
    }

    [AvaloniaTest]
    public async Task AttemptReorder_IntoExistingEarlierBucket_ViewModelSelectionMatchesTreeView()
    {
        var openedQuiz = QuizContentFixtures.EmptyQuiz("Открытый тест") with { UpdatedAt = Now.AddDays(-400) };
        var todayQuiz = QuizContentFixtures.EmptyQuiz("Уже сегодня") with { UpdatedAt = Now };
        var otherQuiz = QuizContentFixtures.EmptyQuiz("Урок 2") with { UpdatedAt = Now.AddDays(-400) };
        using var host = new EditorTestHost(openedQuiz);
        host.QuizService.Seed(todayQuiz, null);
        host.QuizService.SeedLastAttemptAt(todayQuiz.Id, Now);
        host.QuizService.Seed(otherQuiz, null);
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.LastAttemptNewest);
        var window = Show(host);
        var tree = window.GetVisualDescendants().OfType<TreeView>().First();
        var opened = host.Workspace.SelectedNode!;
        Assert.That(ParentBucket(host.Workspace, opened), Is.EqualTo(LibraryDateBucket.NeverTaken));
        Assert.That(
            host.Workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>()
                .Any(group => group.Bucket == LibraryDateBucket.Today),
            Is.True);
        var other = FindItem(host.Workspace, "Урок 2");
        tree.SelectedItems.Add(other);
        Dispatcher.UIThread.RunJobs();

        host.Workspace.SyncQuizLastAttemptAt(host.Editor.Id, Now);
        Dispatcher.UIThread.RunJobs();

        Assert.That(ParentBucket(host.Workspace, opened), Is.EqualTo(LibraryDateBucket.Today));
        Assert.That(host.Workspace.SelectedNode, Is.SameAs(opened));
        Assert.That(host.Workspace.SelectedNode, Is.SameAs(tree.SelectedItem));
        Assert.That(
            host.Workspace.SelectedNodes,
            Is.EquivalentTo(tree.SelectedItems.OfType<ViewModelBase>().ToList()));
        Assert.That(host.Workspace.SelectedNodes, Has.Count.EqualTo(1), "Cross-bucket move collapses multi-selection.");
    }

    [AvaloniaTest]
    public async Task SearchTyping_KeepsContainersOfRowsThatStayVisible()
    {
        var folderId = Guid.NewGuid();
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Открытый тест"));
        host.Folders.Seed(new QuizFolderSummary(folderId, "Геометрия", Day));
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("Урок 1"), folderId);
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("Урок 2"), folderId);
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("Урок 3"), null);
        await host.Workspace.LoadAsync();
        var window = Show(host);
        var nestedRow = TitleBlock(window, "Урок 2");
        var rootRow = TitleBlock(window, "Урок 3");

        foreach (var text in new[] { "у", "ур", "урок", "ур", "" })
        {
            host.Workspace.SearchText = text;
            Dispatcher.UIThread.RunJobs();
        }

        Assert.That(TitleBlock(window, "Урок 2"), Is.SameAs(nestedRow));
        Assert.That(TitleBlock(window, "Урок 3"), Is.SameAs(rootRow));
    }

    [AvaloniaTest]
    [TestCase("search")]
    [TestCase("move-other")]
    [TestCase("reload")]
    public async Task MultiSelection_StaysInSyncWithTreeView(string action)
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Урок открытый"));
        var other = QuizContentFixtures.EmptyQuiz("Урок 2") with { UpdatedAt = Day };
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("Урок 1") with { UpdatedAt = Day }, null);
        host.QuizService.Seed(other, null);
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.LastAttemptNewest);
        var window = Show(host);
        var tree = window.GetVisualDescendants().OfType<TreeView>().First();
        tree.SelectedItems.Add(FindItem(host.Workspace, "Урок 2"));
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.Workspace.SelectedNodes, Has.Count.EqualTo(2));

        switch (action)
        {
            case "search":
                host.Workspace.SearchText = "урок";
                break;
            case "move-other":
                host.Workspace.SyncQuizLastAttemptAt(other.Id, Now);
                break;
            default:
                await host.Workspace.LoadAsync();
                break;
        }

        Dispatcher.UIThread.RunJobs();

        Assert.That(
            host.Workspace.SelectedNodes,
            Is.EquivalentTo(tree.SelectedItems.OfType<ViewModelBase>().ToList()));
        Assert.That(host.Workspace.SelectedNode, Is.SameAs(tree.SelectedItem));
    }

    [AvaloniaTest]
    public async Task HeaderTitle_WhenUnset_CollapsesCardHeaderInQuizWorkspace()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Открытый тест"));
        await host.Workspace.LoadAsync();
        var window = Show(host);
        var treeView = window.GetVisualDescendants().OfType<LibraryTreeView>().Single();

        Assert.That(treeView.HeaderTitle, Is.Null);
        Assert.That(treeView.CardHeader.IsVisible, Is.False);
    }

    private static Window Show(EditorTestHost host)
    {
        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new QuizWorkspaceView { DataContext = host.Workspace }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static LibraryDateBucket ParentBucket(LibraryWorkspaceViewModel workspace, ViewModelBase node)
    {
        if (node is not LibraryItemNodeViewModel item)
        {
            throw new AssertionException("Expected a library item.");
        }

        return workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>()
            .Single(group => group.Items.Contains(item))
            .Bucket;
    }

    private static LibraryItemNodeViewModel FindItem(LibraryWorkspaceViewModel workspace, string title) =>
        workspace.TreeRoots.SelectMany(root => root switch
        {
            ILibraryGroupNode group => group.Items,
            LibraryItemNodeViewModel item => [item],
            _ => []
        }).Single(item => item.DisplayTitle == title);

    private static TextBlock TitleBlock(Window window, string title) =>
        window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(block => block.Name == "ItemTitle" && block.Text == title);
}
