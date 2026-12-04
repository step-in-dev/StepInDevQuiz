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
    private const string LongNestedQuizTitle =
        "Длинное название вложенного теста которое обрезается из-за отступа уровня в папке";
    private const string LongFolderName =
        "Очень длинное название папки которое не помещается даже в максимально открытую панель дерева";

    [AvaloniaTest]
    public void Tip_IsSetOnlyWhenTreeLabelIsCollapsed()
    {
        using var host = new EditorTestHost();
        SeedTree(host.Workspace);

        var window = new Window
        {
            Width = 720,
            Height = 480,
            Content = new QuizWorkspaceView { DataContext = host.Workspace },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var shortLabel = FindLabel(window, ShortTitle);
        var longQuizLabel = FindLabel(window, LongQuizTitle);
        var longNestedQuizLabel = FindLabel(window, LongNestedQuizTitle);
        var longFolderLabel = FindLabel(window, LongFolderName);

        Assert.That(ToolTip.GetTip(shortLabel), Is.Null);
        Assert.That(ToolTip.GetTip(longQuizLabel), Is.EqualTo(LongQuizTitle));
        Assert.That(ToolTip.GetTip(longNestedQuizLabel), Is.EqualTo(LongNestedQuizTitle));
        Assert.That(ToolTip.GetTip(longFolderLabel), Is.EqualTo(LongFolderName));
    }

    internal static void SeedTree(QuizWorkspaceViewModel workspace)
    {
        workspace.TreePaneWidth = UiPreferences.DefaultTreePaneWidth;
        workspace.TreeRoots.Clear();

        var now = DateTimeOffset.UtcNow;
        var folderId = Guid.NewGuid();
        var folder = new LibraryFolderNodeViewModel(folderId, LongFolderName);
        folder.Items.Add(new QuizNodeViewModel(
            new QuizLibraryEntry(Guid.NewGuid(), LongNestedQuizTitle, now, folderId)));

        workspace.TreeRoots.Add(new QuizNodeViewModel(
            new QuizLibraryEntry(Guid.NewGuid(), ShortTitle, now, FolderId: null)));
        workspace.TreeRoots.Add(new QuizNodeViewModel(
            new QuizLibraryEntry(Guid.NewGuid(), LongQuizTitle, now, FolderId: null)));
        workspace.TreeRoots.Add(folder);
    }

    private static TextBlock FindLabel(Window window, string text) =>
        window.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(block => block.Text == text);
}
