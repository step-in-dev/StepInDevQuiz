using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal static class QuizTreeSeed
{
    public const string ShortTitle = "Короткий";
    public const string LongQuizTitle =
        "Очень длинное название теста которое не помещается даже в максимально открытую панель дерева";
    public const string LongVariantTitle = LongQuizTitle + " — вариант 2";
    public const string LongNestedQuizTitle =
        "Длинное название вложенного теста которое обрезается из-за отступа уровня в папке";
    public const string LongFolderName =
        "Очень длинное название папки которое не помещается даже в максимально открытую панель дерева";

    public static void SeedTree(QuizWorkspaceViewModel workspace)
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
}
