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

    [AvaloniaTest]
    public async Task AttemptReorder_ViewModelSelectionMatchesTreeView()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Открытый тест"));
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("Урок 1") with { UpdatedAt = Day }, null);
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("Урок 2") with { UpdatedAt = Day }, null);
        await host.Workspace.LoadAsync();
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.LastAttemptNewest);
        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new QuizWorkspaceView { DataContext = host.Workspace }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var tree = window.GetVisualDescendants().OfType<TreeView>().First();
        var opened = host.Workspace.SelectedNode!;
        var other = host.Workspace.TreeRoots.OfType<LibraryItemNodeViewModel>().First(item => item.DisplayTitle == "Урок 2");
        tree.SelectedItems.Add(other);
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.Workspace.SelectedNodes, Has.Count.EqualTo(2));

        host.Workspace.SyncQuizAttemptStats(host.Editor.Id, 1, Day.AddDays(50));
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Workspace.TreeRoots[0], Is.SameAs(opened));
        Assert.That(host.Workspace.SelectedNode, Is.SameAs(opened));
        Assert.That(
            host.Workspace.SelectedNodes,
            Is.EquivalentTo(tree.SelectedItems.OfType<ViewModelBase>().ToList()));
    }
}
