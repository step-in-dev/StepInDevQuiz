using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class LibraryTreeCountsTests
{
    [AvaloniaTest]
    public async Task FolderItemCounters_RenderInQuizAndCrosswordTrees()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Открытый тест"));
        var quizFolderId = Guid.NewGuid();
        host.Folders.Seed(new QuizFolderSummary(quizFolderId, "Геометрия", DateTimeOffset.UtcNow));
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("Треугольники"), quizFolderId);
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("Окружности"), quizFolderId);
        await host.Workspace.LoadAsync();
        var quizWindow = Show(new QuizWorkspaceView { DataContext = host.Workspace });
        AssertFolderCount(quizWindow, "Геометрия", "2");
        AssertPrimaryLibraryChrome(quizWindow);

        var crosswordFolderId = Guid.NewGuid();
        host.CrosswordFolders.Seed(new CrosswordFolderSummary(crosswordFolderId, "Биология", DateTimeOffset.UtcNow));
        host.CrosswordService.Seed(Crossword("Кот", "CAT001", crosswordFolderId));
        host.CrosswordService.Seed(Crossword("Пёс", "DOG001", crosswordFolderId));
        await host.Shell.CrosswordWorkspace.LoadAsync();
        var crosswordWindow = Show(new CrosswordWorkspaceView { DataContext = host.Shell.CrosswordWorkspace });
        AssertFolderCount(crosswordWindow, "Биология", "2");
        AssertPrimaryLibraryChrome(crosswordWindow);
    }

    private static Window Show(Control content)
    {
        var window = new Window { Width = 960, Height = 560, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static void AssertFolderCount(Window window, string name, string count)
    {
        var row = window.GetVisualDescendants()
            .OfType<TreeViewItem>()
            .Single(item => item.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == name)
                && item.GetVisualDescendants().OfType<TreeViewItem>()
                    .All(child => !child.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == name)));
        var countBlock = row.GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(block =>
                block.Text == count && block.Classes.Contains("tree-group-count") && block.IsVisible);
        Assert.That(BrushColor(countBlock.Foreground), Is.EqualTo(Color.Parse("#1D2A3A")));
        Assert.That(countBlock.Opacity, Is.EqualTo(1));
        var folderIcon = row.GetVisualDescendants().OfType<PathIcon>().First(icon => icon.IsVisible);
        Assert.That(BrushColor(folderIcon.Foreground), Is.EqualTo(Color.Parse("#1D2A3A")));
    }

    private static void AssertPrimaryLibraryChrome(Window window)
    {
        var counts = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(block => block.Classes.Contains("tree-group-count") && block.IsVisible)
            .ToList();
        Assert.That(counts, Is.Not.Empty);
        foreach (var count in counts)
        {
            Assert.That(BrushColor(count.Foreground), Is.EqualTo(Color.Parse("#1D2A3A")));
            Assert.That(count.Opacity, Is.EqualTo(1));
        }

        var actionIcons = window.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("library-section-action"))
            .SelectMany(button => button.GetVisualDescendants().OfType<PathIcon>())
            .ToList();
        Assert.That(actionIcons, Is.Not.Empty);
        foreach (var icon in actionIcons)
        {
            Assert.That(BrushColor(icon.Foreground), Is.EqualTo(Color.Parse("#1D2A3A")));
        }

        var itemIcons = window.GetVisualDescendants()
            .OfType<PathIcon>()
            .Where(icon => icon.Classes.Contains("library-item-icon") && !icon.Classes.Contains("practice") && icon.IsVisible)
            .ToList();
        Assert.That(itemIcons, Is.Not.Empty);
        foreach (var icon in itemIcons)
        {
            Assert.That(BrushColor(icon.Foreground), Is.EqualTo(Color.Parse("#1D2A3A")));
        }
    }

    private static Color BrushColor(IBrush? brush) =>
        brush is ISolidColorBrush solid
            ? solid.Color
            : throw new AssertionException("Ожидалась сплошная кисть.");

    private static CrosswordDetails Crossword(string title, string code, Guid folderId)
    {
        var layout = CrosswordLayout.FromPlacements(
            1,
            3,
            [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное")]);
        var now = DateTimeOffset.UtcNow;
        return new CrosswordDetails(Guid.NewGuid(), title, code, folderId, layout, now, now);
    }
}
