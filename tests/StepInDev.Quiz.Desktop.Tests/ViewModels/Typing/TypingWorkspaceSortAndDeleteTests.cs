using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TypingWorkspaceSortAndDeleteTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.FromHours(3));

    [Test]
    public async Task Sort_TitleThenUpdatedNewest_UsesDateBucketsAndPersists()
    {
        using var host = new EditorTestHost();
        host.TypingTexts.Seed(Details("Кот", Now.AddDays(-40)));
        host.TypingTexts.Seed(Details("Дом", Now.AddHours(-1)));
        var workspace = host.Shell.TypingWorkspace;
        workspace.NowProvider = () => Now;
        await workspace.LoadAsync();

        Assert.That(workspace.SortOrder, Is.EqualTo(LibrarySortOrder.Title));
        Assert.That(
            workspace.TreeRoots.OfType<TypingTextNodeViewModel>().Select(node => node.DisplayTitle),
            Is.EqualTo(["Дом", "Кот"]));

        workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        Assert.That(workspace.ShowsDateGroups, Is.True);
        Assert.That(TitlesIn(workspace, LibraryDateBucket.Today), Is.EqualTo(["Дом"]));
        Assert.That(TitlesIn(workspace, LibraryDateBucket.Older), Is.EqualTo(["Кот"]));
        Assert.That((await host.UiPreferences.Load()).TypingSortOrder, Is.EqualTo(LibrarySortOrder.UpdatedNewest));
    }

    [Test]
    public async Task CollapsedFolder_PersistsAndRestoresOnReload()
    {
        var folderId = Guid.NewGuid();
        using var host = new EditorTestHost();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", Now));
        host.TypingTexts.Seed(Details("Кот", Now, folderId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        workspace.FindFolderNode(folderId)!.IsExpanded = false;

        Assert.That((await host.UiPreferences.Load()).TypingCollapsedFolderIds, Is.EqualTo(new[] { folderId }));

        await workspace.LoadAsync();
        Assert.That(workspace.FindFolderNode(folderId)!.IsExpanded, Is.False);
    }

    [Test]
    public async Task MultiSelectDelete_RemovesBothTexts()
    {
        using var host = new EditorTestHost();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: firstId));
        host.TypingTexts.Seed(Details("Дом", Now, id: secondId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        var first = workspace.FindCustomNode(firstId)!;
        var second = workspace.FindCustomNode(secondId)!;
        workspace.SetSelectedNodes([first, second]);
        string? confirmMessage = null;
        workspace.ConfirmAsync = (_, message) =>
        {
            confirmMessage = message;
            return Task.FromResult(true);
        };

        await workspace.DeleteSelectedCommand.ExecuteAsync(null);

        Assert.That(
            confirmMessage,
            Is.EqualTo("Удалить выбранные элементы? Папки и тексты будут удалены безвозвратно."));
        Assert.That(host.TypingTexts.Items.ContainsKey(firstId), Is.False);
        Assert.That(host.TypingTexts.Items.ContainsKey(secondId), Is.False);
        Assert.That(workspace.TreeRoots.OfType<TypingTextNodeViewModel>(), Is.Empty);
    }

    [Test]
    public async Task MoveItemByDrag_ToRoot_ClearsFolderId()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var id = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", Now));
        host.TypingTexts.Seed(Details("Кот", Now, folderId, id));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        Assert.That(workspace.FindCustomNode(id)!.FolderId, Is.EqualTo(folderId));

        await workspace.MoveItemByDragAsync(id, null);

        Assert.That(host.TypingTexts.Items[id].FolderId, Is.Null);
        Assert.That(workspace.FindCustomNode(id)!.FolderId, Is.Null);
        Assert.That(workspace.FindFolderNode(folderId)!.ItemCount, Is.EqualTo(0));
    }

    private static List<string> TitlesIn(TypingWorkspaceViewModel workspace, LibraryDateBucket bucket) =>
        workspace.TreeRoots
            .OfType<LibraryDateGroupNodeViewModel>()
            .Single(group => group.Bucket == bucket)
            .Items
            .Select(item => item.DisplayTitle)
            .ToList();

    private static TypingTextDetails Details(
        string title,
        DateTimeOffset updatedAt,
        Guid? folderId = null,
        Guid? id = null) =>
        new(id ?? Guid.NewGuid(), title, TypingLanguage.Ru, "Кот сидит на окне.", "AAAAAA", folderId, updatedAt, updatedAt);
}
