using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal static class CrosswordTreeSeed
{
    public const string ShortTitle = "Короткий";
    public const string LongCrosswordTitle =
        "Очень длинное название кроссворда которое не помещается даже в максимально открытую панель дерева";
    public const string LongNestedCrosswordTitle =
        "Длинное название вложенного кроссворда которое обрезается из-за отступа уровня в папке";
    public const string LongFolderName =
        "Очень длинное название папки которое не помещается даже в максимально открытую панель дерева";

    public static void SeedTree(CrosswordWorkspaceViewModel workspace)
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
}
