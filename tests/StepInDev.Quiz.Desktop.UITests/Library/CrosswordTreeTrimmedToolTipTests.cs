using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class CrosswordTreeTrimmedToolTipTests
{
    [AvaloniaTest]
    public void FolderTipIsTrimOnly_ItemRowsAlwaysShowRichTip()
    {
        using var host = new EditorTestHost();
        CrosswordTreeSeed.SeedTree(host.Shell.CrosswordWorkspace);

        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new CrosswordWorkspaceView { DataContext = host.Shell.CrosswordWorkspace }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var shortLabel = FindLabel(window, CrosswordTreeSeed.ShortTitle);
        var longCrosswordLabel = FindLabel(window, CrosswordTreeSeed.LongCrosswordTitle);
        var longNestedLabel = FindLabel(window, CrosswordTreeSeed.LongNestedCrosswordTitle);
        var longFolderLabel = FindLabel(window, CrosswordTreeSeed.LongFolderName);

        Assert.That(ToolTip.GetTip(longFolderLabel), Is.EqualTo(CrosswordTreeSeed.LongFolderName));
        Assert.That(RowTip(shortLabel), Does.StartWith(CrosswordTreeSeed.ShortTitle + "\nИзменён: "));
        Assert.That(RowTip(longCrosswordLabel), Does.StartWith(CrosswordTreeSeed.LongCrosswordTitle + "\nИзменён: "));
        Assert.That(RowTip(longCrosswordLabel), Does.Not.Contain("Код:"));
        Assert.That(RowTip(longNestedLabel), Does.StartWith(CrosswordTreeSeed.LongNestedCrosswordTitle + "\n"));
    }

    private static string? RowTip(TextBlock label) => ToolTip.GetTip((Control)label.Parent!) as string;

    private static TextBlock FindLabel(Window window, string text) =>
        window.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(block => block.Text == text);
}
