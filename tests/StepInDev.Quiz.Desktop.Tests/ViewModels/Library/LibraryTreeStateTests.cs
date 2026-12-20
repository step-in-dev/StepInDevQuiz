using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class LibraryTreeStateTests
{
    private static readonly DateTimeOffset Day = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid GeometryId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Test]
    public void FindSelectionTarget_ResolvesVisibleCustomItemAndFolder()
    {
        var quiz = Quiz("Урок 1");
        var tree = ProjectedTree(LibrarySortOrder.Title, [quiz]);

        Assert.That(tree.FindSelectionTarget(LibraryTarget.CustomItem(quiz.Id)), Is.SameAs(quiz));
        Assert.That(
            tree.FindSelectionTarget(LibraryTarget.Folder(GeometryId)),
            Is.InstanceOf<LibraryFolderNodeViewModel>());
        Assert.That(tree.FindSelectionTarget(LibraryTarget.BuiltInItem("ru-warmup-01")), Is.Null);
        Assert.That(tree.FindSelectionTarget(LibraryTarget.WorkspacePanel("catalog")), Is.Null);
    }

    [Test]
    public void FindSelectionTarget_VanishedDateGroup_FallsBackToOpenedCustomItem()
    {
        var today = Quiz("Сегодняшний", Day);
        var older = Quiz("Старый", Day.AddDays(-400));
        var tree = new LibraryTreeState();
        tree.SetSnapshot([], [today, older]);
        tree.ShowProjection(tree.Project(LibrarySortOrder.UpdatedNewest, string.Empty, Day), (_, _) => { });

        Assert.That(
            tree.FindSelectionTarget(LibraryTarget.DateGroup(LibraryDateBucket.Older)),
            Is.InstanceOf<LibraryDateGroupNodeViewModel>());

        tree.SetSnapshot([], [today]);
        tree.ShowProjection(tree.Project(LibrarySortOrder.UpdatedNewest, string.Empty, Day), (_, _) => { });

        Assert.That(
            tree.FindSelectionTarget(
                LibraryTarget.DateGroup(LibraryDateBucket.Older),
                LibraryTarget.CustomItem(today.Id)),
            Is.SameAs(today));
        Assert.That(
            tree.FindSelectionTarget(LibraryTarget.DateGroup(LibraryDateBucket.Older)),
            Is.Null);
    }

    private static LibraryTreeState ProjectedTree(
        LibrarySortOrder sortOrder,
        IReadOnlyList<QuizNodeViewModel> items)
    {
        var tree = new LibraryTreeState();
        tree.SetSnapshot([(GeometryId, "Геометрия")], items);
        tree.ShowProjection(tree.Project(sortOrder, string.Empty), (_, _) => { });
        return tree;
    }

    private static QuizNodeViewModel Quiz(string title, DateTimeOffset? updatedAt = null) =>
        new(new QuizLibraryEntry(Guid.NewGuid(), title, updatedAt ?? Day, FolderId: null));
}
