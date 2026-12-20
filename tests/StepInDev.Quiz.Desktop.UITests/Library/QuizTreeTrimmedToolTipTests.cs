using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class QuizTreeTrimmedToolTipTests
{
    private const string ShortTitle = "Короткий";
    private const string LongQuizTitle =
        "Очень длинное название теста которое не помещается даже в максимально открытую панель дерева";
    private const string LongVariantTitle = LongQuizTitle + " — вариант 2";
    private const string LongNestedQuizTitle =
        "Длинное название вложенного теста которое обрезается из-за отступа уровня в папке";
    private const string LongFolderName =
        "Очень длинное название папки которое не помещается даже в максимально открытую панель дерева";

    [AvaloniaTest]
    public void FolderTipIsTrimOnly_ItemRowsAlwaysShowRichTip()
    {
        using var host = new EditorTestHost();
        SeedTree(host.Workspace);
        var window = ShowWorkspace(host.Workspace);

        var shortLabel = FindLabel(window, ShortTitle);
        var longQuizLabels = FindLabels(window, LongQuizTitle);
        var longNestedQuizLabel = FindLabel(window, LongNestedQuizTitle);
        var longFolderLabel = FindLabel(window, LongFolderName);

        Assert.That(ToolTip.GetTip(longFolderLabel), Is.EqualTo(LongFolderName));
        Assert.That(RowTip(shortLabel), Does.StartWith(ShortTitle + "\nИзменён: "));
        Assert.That(RowTip(shortLabel), Does.Not.Contain("Режим:"));
        Assert.That(RowTip(longNestedQuizLabel), Does.StartWith(LongNestedQuizTitle + "\n"));
        var longTips = longQuizLabels.Select(RowTip).ToList();
        Assert.That(longTips, Has.Count.EqualTo(2));
        Assert.That(longTips, Has.One.StartsWith(LongQuizTitle + "\n"));
        Assert.That(longTips, Has.One.StartsWith(LongVariantTitle + "\n"));
    }

    [AvaloniaTest]
    public void VariantBadges_StayVisibleOnLongTitlesAtDefaultPaneWidth()
    {
        using var host = new EditorTestHost();
        SeedTree(host.Workspace);
        var window = ShowWorkspace(host.Workspace);

        var badges = window.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Name == "VariantBadge" && border.IsEffectivelyVisible)
            .ToList();
        var tree = window.GetVisualDescendants().OfType<TreeView>().Single(view => view.Name == "LibraryTree");
        var treeRight = tree.TranslatePoint(new Point(tree.Bounds.Width, 0), window)!.Value.X;

        Assert.That(
            badges.Select(badge => ((TextBlock)badge.Child!).Text).Order().ToList(),
            Is.EqualTo(["В1", "В2"]));
        foreach (var badge in badges)
        {
            var badgeRight = badge.TranslatePoint(new Point(badge.Bounds.Width, 0), window)!.Value.X;
            Assert.That(badge.Bounds.Width, Is.GreaterThan(10));
            Assert.That(badgeRight, Is.LessThanOrEqualTo(treeRight));
        }
    }

    internal static void SeedTree(QuizWorkspaceViewModel workspace)
    {
        workspace.Shell.TreePaneWidth = UiPreferences.DefaultTreePaneWidth;
        workspace.TreeRoots.Clear();

        var now = DateTimeOffset.UtcNow;
        var folderId = Guid.NewGuid();
        var folder = new LibraryFolderNodeViewModel(folderId, LongFolderName);
        folder.Items.Add(new QuizNodeViewModel(
            new QuizLibraryEntry(Guid.NewGuid(), LongNestedQuizTitle, now, folderId)));

        var rootItems = new List<LibraryItemNodeViewModel>
        {
            new QuizNodeViewModel(new QuizLibraryEntry(Guid.NewGuid(), ShortTitle, now, FolderId: null)),
            new QuizNodeViewModel(new QuizLibraryEntry(Guid.NewGuid(), LongQuizTitle, now, FolderId: null)),
            new QuizNodeViewModel(new QuizLibraryEntry(Guid.NewGuid(), LongVariantTitle, now, FolderId: null)),
        };
        QuizVariantBadgeResolver.Apply(rootItems);
        workspace.TreeRoots.Add(folder);
        foreach (var item in rootItems)
        {
            workspace.TreeRoots.Add(item);
        }
    }

    private static Window ShowWorkspace(QuizWorkspaceViewModel workspace)
    {
        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new QuizWorkspaceView { DataContext = workspace },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static string? RowTip(TextBlock label) => ToolTip.GetTip((Control)label.Parent!) as string;

    private static TextBlock FindLabel(Window window, string text) => FindLabels(window, text)[0];

    private static List<TextBlock> FindLabels(Window window, string text) =>
        window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(block => block.Text == text)
            .ToList();
}
