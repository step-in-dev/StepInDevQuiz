using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class CrosswordTreeTrimmedToolTipTests
{
    private const string ShortTitle = "Короткий";
    private const string LongCrosswordTitle =
        "Очень длинное название кроссворда которое не помещается даже в максимально открытую панель дерева";
    private const string LongNestedCrosswordTitle =
        "Длинное название вложенного кроссворда которое обрезается из-за отступа уровня в папке";
    private const string LongFolderName =
        "Очень длинное название папки которое не помещается даже в максимально открытую панель дерева";

    [AvaloniaTest]
    public void FolderTipIsTrimOnly_ItemRowsAlwaysShowRichTip()
    {
        using var host = new EditorTestHost();
        SeedTree(host.Shell.CrosswordWorkspace);

        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new CrosswordWorkspaceView { DataContext = host.Shell.CrosswordWorkspace }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var shortLabel = FindLabel(window, ShortTitle);
        var longCrosswordLabel = FindLabel(window, LongCrosswordTitle);
        var longNestedLabel = FindLabel(window, LongNestedCrosswordTitle);
        var longFolderLabel = FindLabel(window, LongFolderName);

        Assert.That(ToolTip.GetTip(longFolderLabel), Is.EqualTo(LongFolderName));
        Assert.That(RowTip(shortLabel), Does.StartWith(ShortTitle + "\nИзменён: "));
        Assert.That(RowTip(longCrosswordLabel), Does.StartWith(LongCrosswordTitle + "\nИзменён: "));
        Assert.That(RowTip(longCrosswordLabel), Does.Not.Contain("Код:"));
        Assert.That(RowTip(longNestedLabel), Does.StartWith(LongNestedCrosswordTitle + "\n"));
    }

    internal static void SeedTree(CrosswordWorkspaceViewModel workspace)
    {
        workspace.Shell.TreePaneWidth = UiPreferences.DefaultTreePaneWidth;
        workspace.TreeRoots.Clear();

        var now = DateTimeOffset.UtcNow;
        var folderId = Guid.NewGuid();
        var folder = new LibraryFolderNodeViewModel(folderId, LongFolderName);
        folder.Items.Add(new CrosswordNodeViewModel(
            new CrosswordLibraryEntry(Guid.NewGuid(), LongNestedCrosswordTitle, now, folderId)));

        workspace.TreeRoots.Add(new CrosswordNodeViewModel(
            new CrosswordLibraryEntry(Guid.NewGuid(), ShortTitle, now, FolderId: null)));
        workspace.TreeRoots.Add(new CrosswordNodeViewModel(
            new CrosswordLibraryEntry(Guid.NewGuid(), LongCrosswordTitle, now, FolderId: null, now, "CRS234")));
        workspace.TreeRoots.Add(folder);
    }

    private static string? RowTip(TextBlock label) => ToolTip.GetTip((Control)label.Parent!) as string;

    private static TextBlock FindLabel(Window window, string text) =>
        window.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(block => block.Text == text);
}
