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
public sealed class LibraryTreeSortMenuTests
{
    private static readonly DateTimeOffset Day = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [AvaloniaTest]
    public async Task QuizSortMenu_ClicksApplyEachOrderAndPersist()
    {
        var folderId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Б тест") with { UpdatedAt = Day });
        host.Folders.Seed(new QuizFolderSummary(folderId, "Геометрия", Day));
        var older = QuizContentFixtures.EmptyQuiz("А тест") with { UpdatedAt = Day.AddDays(-5) };
        host.QuizService.Seed(older, null);
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("В тест") with { UpdatedAt = Day.AddDays(-9) }, null);
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("Г в папке") with { UpdatedAt = Day.AddDays(-2) }, folderId);
        host.QuizService.SeedLastAttemptAt(older.Id, Day.AddDays(1));
        await host.Workspace.LoadAsync();
        Assert.That(host.Workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Select(folder => folder.Name), Is.EqualTo(["Геометрия"]));
        var window = Show(new QuizWorkspaceView { DataContext = host.Workspace });

        ClickSortItem(window, "Недавно изменённые");
        Assert.That(host.Workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>(), Is.Empty);
        Assert.That(host.Workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>(), Is.Not.Empty);
        Assert.That(Titles(host.Workspace), Is.EqualTo(["Б тест", "Г в папке", "А тест", "В тест"]));

        ClickSortItem(window, "Недавно проведённые");
        Assert.That(host.Workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>(), Is.Empty);
        Assert.That(host.Workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>(), Is.Not.Empty);
        Assert.That(Titles(host.Workspace), Is.EqualTo(["А тест", "Б тест", "Г в папке", "В тест"]));
        Assert.That((await host.UiPreferences.Load()).QuizSortOrder, Is.EqualTo(LibrarySortOrder.LastAttemptNewest));

        ClickSortItem(window, "По названию");
        Assert.That(host.Workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Select(folder => folder.Name), Is.EqualTo(["Геометрия"]));
        Assert.That(host.Workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>(), Is.Empty);
        Assert.That(Titles(host.Workspace), Is.EqualTo(["Г в папке", "А тест", "Б тест", "В тест"]));
        Assert.That(host.Workspace.SortOrder, Is.EqualTo(LibrarySortOrder.Title));
    }

    [AvaloniaTest]
    public void CrosswordSortMenu_HidesLastAttemptOrder()
    {
        using var host = new EditorTestHost();
        var window = Show(new CrosswordWorkspaceView { DataContext = host.Shell.CrosswordWorkspace });

        OpenSortMenu(window);

        Assert.That(MenuItem(window, "Недавно изменённые").IsVisible, Is.True);
        Assert.That(MenuItem(window, "Недавно проведённые").IsVisible, Is.False);
    }

    private static Window Show(Control content)
    {
        var window = new Window { Width = 720, Height = 480, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static void ClickSortItem(Window window, string header)
    {
        OpenSortMenu(window);
        var item = MenuItem(window, header);
        var center = new Point(Math.Max(item.Bounds.Width / 2, 8), Math.Max(item.Bounds.Height / 2, 8));
        var clickInWindow = item.TranslatePoint(center, window)
            ?? throw new AssertionException("Click point should map onto the window.");
        window.MouseMove(clickInWindow);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void OpenSortMenu(Window window)
    {
        var button = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "SortButton");
        button.Flyout!.ShowAt(button);
        Dispatcher.UIThread.RunJobs();
    }

    private static MenuItem MenuItem(Window window, string header) =>
        window.GetVisualDescendants()
            .OfType<MenuItem>()
            .FirstOrDefault(item => item.Header?.ToString() == header)
        ?? throw new AssertionException($"Menu item «{header}» should be in the open flyout.");

    private static List<string> Titles(LibraryWorkspaceViewModel workspace) =>
        workspace.TreeRoots.SelectMany(root => root switch
        {
            ILibraryGroupNode group => group.Items.Select(item => item.DisplayTitle),
            LibraryItemNodeViewModel item => [item.DisplayTitle],
            _ => []
        }).ToList();
}
