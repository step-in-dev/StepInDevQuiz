using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class LibrarySearchAndSortTests
{
    private static readonly DateTimeOffset Day = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid GeometryId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Test]
    public async Task Load_TitleSort_UsesNaturalOrderAndVariantBadges()
    {
        using var host = CreateHost();

        await host.Workspace.LoadAsync();

        Assert.That(RootTitles(host.Workspace), Is.EqualTo(
            ["Открытый тест", "Урок 1", "Урок 1 — вариант 2", "Урок 2", "Урок 10"]));
        var lesson = RootItem(host.Workspace, "Урок 1");
        var variant = RootItem(host.Workspace, "Урок 1 — вариант 2");
        Assert.That(lesson.VariantBadgeText, Is.EqualTo("В1"));
        Assert.That(variant.VariantBadgeText, Is.EqualTo("В2"));
        Assert.That(variant.TreeTitle, Is.EqualTo("Урок 1"));
    }

    [Test]
    public async Task Search_ByTitle_ExpandsCollapsedFolderWithoutPersistingIt()
    {
        using var host = CreateHost();
        await host.UiPreferences.Save(UiPreferences.Empty with { QuizCollapsedFolderIds = [GeometryId] });
        await host.Workspace.LoadAsync();
        Assert.That(Folder(host.Workspace).IsExpanded, Is.False);

        host.Workspace.SearchText = "треуг";

        var folder = Folder(host.Workspace);
        Assert.That(folder.IsExpanded, Is.True);
        Assert.That(folder.Items.Select(item => item.DisplayTitle).ToList(), Is.EqualTo(["Треугольники"]));
        Assert.That(RootTitles(host.Workspace), Is.Empty);
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.EqualTo(new[] { GeometryId }));

        folder.IsExpanded = false;
        folder.IsExpanded = true;
        host.Workspace.ClearSearchCommand.Execute(null);

        Assert.That(Folder(host.Workspace).IsExpanded, Is.False, "Saved collapsed state returns after search.");
        Assert.That(Folder(host.Workspace).Items, Has.Count.EqualTo(2));
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.EqualTo(new[] { GeometryId }));
    }

    [Test]
    public async Task Search_ByFolderName_ShowsAllFolderItems()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();

        host.Workspace.SearchText = "Геометр";

        Assert.That(Folder(host.Workspace).Items, Has.Count.EqualTo(2));
        Assert.That(RootTitles(host.Workspace), Is.Empty);
    }

    [Test]
    public async Task Search_ByJoinCode_FindsQuiz()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();

        host.Workspace.SearchText = "zx9q";

        Assert.That(RootTitles(host.Workspace), Is.EqualTo(["Урок 10"]));
        Assert.That(host.Workspace.HasNoSearchResults, Is.False);
    }

    [Test]
    public async Task Search_NoMatches_ShowsEmptyStateUntilCleared()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();

        host.Workspace.SearchText = "несуществующий";

        Assert.That(host.Workspace.TreeRoots, Is.Empty);
        Assert.That(host.Workspace.HasNoSearchResults, Is.True);

        host.Workspace.ClearSearchCommand.Execute(null);

        Assert.That(host.Workspace.HasNoSearchResults, Is.False);
        Assert.That(host.Workspace.TreeRoots, Is.Not.Empty);
        Assert.That(host.Workspace.SelectedNode, Is.InstanceOf<QuizNodeViewModel>(), "Opened quiz is reselected.");
    }

    [Test]
    public async Task NewQuiz_WhileSearchHidesIt_ClearsSearchAndSelectsNewQuiz()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.SearchText = "Урок";

        await host.Workspace.NewQuizCommand.ExecuteAsync(null);

        Assert.That(host.Workspace.SearchText, Is.Empty);
        Assert.That(host.Workspace.SelectedNode, Is.InstanceOf<QuizNodeViewModel>());
        Assert.That(((QuizNodeViewModel)host.Workspace.SelectedNode!).DisplayTitle, Is.EqualTo("Новый квиз"));
    }

    [Test]
    public async Task SetSortOrder_UpdatedNewest_ReordersAndPersists()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();

        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        Assert.That(host.Workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>(), Is.Empty);
        Assert.That(VisibleItemTitles(host.Workspace), Is.EqualTo(
            ["Урок 10", "Урок 2", "Урок 1 — вариант 2", "Урок 1", "Окружности", "Треугольники", "Открытый тест"]));
        Assert.That(host.Workspace.IsNonDefaultSort, Is.True);
        Assert.That(host.Workspace.IsDateGrouped, Is.True);
        Assert.That((await host.UiPreferences.Load()).QuizSortOrder, Is.EqualTo(LibrarySortOrder.UpdatedNewest));
    }

    [Test]
    public async Task SetSortOrder_LastAttemptNewest_PutsTakenFirstThenNewestUpdated()
    {
        using var host = CreateHost();
        host.QuizService.SeedLastAttemptAt(Id(host, "Урок 1"), Day.AddDays(20));
        host.QuizService.SeedLastAttemptAt(Id(host, "Урок 2"), Day.AddDays(30));
        await host.Workspace.LoadAsync();

        host.Workspace.SortOrder = LibrarySortOrder.LastAttemptNewest;

        Assert.That(VisibleItemTitles(host.Workspace), Is.EqualTo(
            ["Урок 2", "Урок 1", "Урок 10", "Урок 1 — вариант 2", "Окружности", "Треугольники", "Открытый тест"]));
        Assert.That(
            host.Workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>().Select(group => group.Name),
            Does.Contain("Не проводились"));
    }

    [Test]
    public async Task Load_RestoresPersistedSortOrder()
    {
        using var host = CreateHost();
        await host.UiPreferences.Save(UiPreferences.Empty with { QuizSortOrder = LibrarySortOrder.UpdatedNewest });

        await host.Workspace.LoadAsync();

        Assert.That(host.Workspace.SortOrder, Is.EqualTo(LibrarySortOrder.UpdatedNewest));
        Assert.That(VisibleItemTitles(host.Workspace)[0], Is.EqualTo("Урок 10"));
    }

    [Test]
    public async Task OpenedQuiz_EditorChangesAndLastAttempt_SyncToTreeNode()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        var node = (QuizNodeViewModel)host.Workspace.SelectedNode!;
        Assert.That(node.Id, Is.EqualTo(host.Editor.Id));

        host.Editor.Mode = QuizMode.Practice;

        Assert.That(node.IsPracticeMode, Is.True);

        host.Workspace.SyncQuizLastAttemptAt(node.Id, Day.AddDays(40));

        Assert.That(node.LastAttemptAt, Is.EqualTo(Day.AddDays(40)));
        Assert.That(node.ToolTipText, Does.Contain("Проведён: "));

        host.Workspace.SyncQuizLastAttemptAt(node.Id, null);

        Assert.That(node.LastAttemptAt, Is.Null);
        Assert.That(node.ToolTipText, Does.Not.Contain("Проведён: "));
    }

    [Test]
    public async Task Crosswords_SortPersistsSeparatelyAndSearchMatchesCode()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        host.CrosswordService.Seed(Crossword("Животные", "ANML42", Day));
        host.CrosswordService.Seed(Crossword("Растения", "PLNT77", Day.AddDays(1)));
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();

        workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        workspace.SearchText = "anml";

        var preferences = await host.UiPreferences.Load();
        Assert.That(preferences.CrosswordSortOrder, Is.EqualTo(LibrarySortOrder.UpdatedNewest));
        Assert.That(preferences.QuizSortOrder, Is.EqualTo(LibrarySortOrder.Title));
        Assert.That(workspace.SupportsLastAttemptSort, Is.False);
        Assert.That(VisibleItemTitles(workspace), Is.EqualTo(["Животные"]));
        Assert.That(VisibleItem(workspace, "Животные").SearchCode, Is.EqualTo("ANML42"));
    }

    [Test]
    public async Task LastAttemptReorder_KeepsDateGroupSelection()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        var now = Day.AddDays(60);
        host.Workspace.NowProvider = () => now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.LastAttemptNewest);
        var group = host.Workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>()
            .Single(node => node.Items.Any(item => item.Id == host.Editor.Id));
        host.Workspace.SelectedNode = group;
        host.Workspace.SetSelectedNodes([group]);

        host.Workspace.SyncQuizLastAttemptAt(host.Editor.Id, now);

        Assert.That(VisibleItemTitles(host.Workspace)[0], Is.EqualTo("Открытый тест"));
        Assert.That(
            host.Workspace.SelectedNode,
            Is.InstanceOf<LibraryDateGroupNodeViewModel>()
                .And.Property(nameof(LibraryDateGroupNodeViewModel.Bucket)).EqualTo(group.Bucket));
    }

    [Test]
    public async Task EditorSave_RefreshesOpenedRowUpdatedAtAndReorders()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        var node = (QuizNodeViewModel)host.Workspace.SelectedNode!;
        Assert.That(VisibleItemTitles(host.Workspace)[^1], Is.EqualTo("Открытый тест"));
        var before = DateTimeOffset.UtcNow;

        host.Editor.Mode = QuizMode.Practice;
        await host.Editor.SaveQuietAsync();

        Assert.That(node.UpdatedAt, Is.GreaterThanOrEqualTo(before));
        Assert.That(VisibleItemTitles(host.Workspace)[0], Is.EqualTo("Открытый тест"));
        Assert.That(host.Workspace.SelectedNode, Is.SameAs(node));
    }

    [Test]
    public async Task Reload_SyncsOpenedEditorMetadataIntoNewSnapshotNode()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Editor.Mode = QuizMode.Practice;

        await host.Workspace.LoadAsync();

        var node = (QuizNodeViewModel)RootItem(host.Workspace, "Открытый тест");
        Assert.That(node.IsPracticeMode, Is.True);
    }

    [Test]
    public async Task Reload_KeepsSearchWhenOpenedQuizIsHidden()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.SearchText = "Урок";

        await host.Workspace.LoadAsync();

        Assert.That(host.Workspace.SearchText, Is.EqualTo("Урок"));
        Assert.That(RootTitles(host.Workspace), Does.Not.Contain("Открытый тест"));
    }

    [Test]
    public async Task RegenerateCode_RefreshesQuizRowUpdatedAt()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        host.Editor.Code = "NEWQ2B";

        Assert.That(VisibleItemTitles(host.Workspace)[0], Is.EqualTo("Открытый тест"));
        Assert.That(((QuizNodeViewModel)host.Workspace.SelectedNode!).SearchCode, Is.EqualTo("NEWQ2B"));
    }

    [Test]
    public async Task Crosswords_SaveAndCodeChange_RefreshOpenedRowUpdatedAt()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var alpha = Crossword("Животные", "ANML42", Day);
        host.CrosswordService.Seed(alpha);
        host.CrosswordService.Seed(Crossword("Растения", "PLNT77", Day.AddDays(1)));
        host.CrosswordService.Seed(Crossword("Столицы", "CPTL55", Day.AddDays(2)));
        Seed(host, "Новый тест", Day.AddDays(10));
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();
        await host.Workspace.LoadAsync();
        workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        var quizOrder = VisibleItemTitles(host.Workspace);
        var details = new CrosswordDetailsViewModel(host.Shell, workspace, alpha);
        workspace.AttachDetailsForTests(details);
        Assert.That(VisibleItemTitles(workspace), Is.EqualTo(["Столицы", "Растения", "Животные"]));

        details.Title = "Животные и птицы";
        await host.Shell.FlushOpenWorkspacesAsync();

        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
        Assert.That(VisibleItemTitles(workspace)[0], Is.EqualTo("Животные и птицы"));
        Assert.That(VisibleItemTitles(host.Workspace), Is.EqualTo(quizOrder), "a crossword save must not stamp the quiz row");

        details.Code = "NEWC2B";
        var node = (CrosswordNodeViewModel)VisibleItem(workspace, "Животные и птицы");
        Assert.That(node.SearchCode, Is.EqualTo("NEWC2B"));
        Assert.That(node.UpdatedAt, Is.GreaterThan(Day.AddDays(2)));
    }

    [Test]
    public void RecordCollapsedFolderIds_AppliesImmediately_RollsBackOnlyIfNotSuperseded()
    {
        var other = Guid.NewGuid();
        var tree = new LibraryTreeState { CollapsedFolderIds = [other] };

        var rollback = tree.RecordCollapsedFolderIds([GeometryId]);
        Assert.That(tree.CollapsedFolderIds, Is.EquivalentTo(new[] { GeometryId }));
        rollback();
        Assert.That(tree.CollapsedFolderIds, Is.EquivalentTo(new[] { other }));

        var stale = tree.RecordCollapsedFolderIds([GeometryId]);
        tree.RecordCollapsedFolderIds([]);
        stale();
        Assert.That(tree.CollapsedFolderIds, Is.Empty);
    }

    [Test]
    public async Task RevealInCollapsedFolder_FailedSave_KeepsCollapsedStateMatchingDisk()
    {
        using var host = CreateHost();
        await host.UiPreferences.Save(UiPreferences.Empty with { QuizCollapsedFolderIds = [GeometryId] });
        await host.Workspace.LoadAsync();
        host.UiPreferences.FailNextUpdateCount = 1;
        host.UiPreferences.UpdateFailureMessage = "Диск недоступен";

        await host.Workspace.SelectQuizAsync(Id(host, "Треугольники"));

        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));
        Assert.That(Folder(host.Workspace).IsExpanded, Is.True);
        host.Workspace.SearchText = "Урок";
        host.Workspace.ClearSearchCommand.Execute(null);
        Assert.That(Folder(host.Workspace).IsExpanded, Is.False, "The failed write rolls back to the saved collapsed state.");
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.EqualTo(new[] { GeometryId }));
    }

    [Test]
    public void FindSelectionTarget_ItemHiddenBySearch_FallsBackToShownFolder()
    {
        var quiz = new QuizNodeViewModel(new QuizLibraryEntry(Guid.NewGuid(), "Урок 1", Day, FolderId: null));
        var tree = new LibraryTreeState();
        tree.SetSnapshot([(GeometryId, "Геометрия")], [quiz]);

        tree.ShowProjection(tree.Project(LibrarySortOrder.Title, "Геом"), (_, _) => { });

        Assert.That(tree.FindSelectionTarget(quiz.Id, GeometryId), Is.InstanceOf<LibraryFolderNodeViewModel>());
        Assert.That(tree.FindSelectionTarget(quiz.Id, folderId: null), Is.Null);
    }

    [Test]
    public void IsHiddenTarget_NewFolderHiddenBySearch_EvenWhenOpenQuizIsVisible()
    {
        var quiz = new QuizNodeViewModel(new QuizLibraryEntry(Guid.NewGuid(), "Урок 1", Day, FolderId: null));
        var tree = new LibraryTreeState();
        tree.SetSnapshot([(GeometryId, "Геометрия")], [quiz]);

        var projection = tree.Project(LibrarySortOrder.Title, "Урок");

        Assert.That(tree.IsHiddenTarget(projection, quiz.Id, GeometryId), Is.True);
        Assert.That(tree.IsHiddenTarget(projection, quiz.Id, folderId: null), Is.False);
    }

    [Test]
    public async Task FolderItemCount_TracksAddMoveAndFilter()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        var folder = Folder(host.Workspace);
        Assert.That(folder.ItemCount, Is.EqualTo(2));

        var movedId = Id(host, "Урок 1");
        await host.Workspace.MoveItemByDragAsync(movedId, GeometryId);
        Assert.That(Folder(host.Workspace).ItemCount, Is.EqualTo(3));

        host.Workspace.SearchText = "треуг";
        Assert.That(Folder(host.Workspace).ItemCount, Is.EqualTo(1));

        host.Workspace.ClearSearchCommand.Execute(null);
        Assert.That(Folder(host.Workspace).ItemCount, Is.EqualTo(3));
    }

    private static EditorTestHost CreateHost()
    {
        var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Открытый тест"));
        host.Folders.Seed(new QuizFolderSummary(GeometryId, "Геометрия", Day));
        Seed(host, "Урок 1", Day.AddDays(1));
        Seed(host, "Урок 1 — вариант 2", Day.AddDays(2));
        Seed(host, "Урок 2", Day.AddDays(3));
        Seed(host, "Урок 10", Day.AddDays(4), code: "ZX9Q2B");
        Seed(host, "Треугольники", Day, GeometryId);
        Seed(host, "Окружности", Day, GeometryId);
        return host;
    }

    private static void Seed(EditorTestHost host, string title, DateTimeOffset updatedAt, Guid? folderId = null, string code = "AAAA2B")
    {
        var content = QuizContentFixtures.EmptyQuiz(title) with { UpdatedAt = updatedAt, Code = code };
        host.QuizService.Seed(content, folderId);
    }

    private static CrosswordDetails Crossword(string title, string code, DateTimeOffset updatedAt) =>
        CrosswordFixtures.Details(title) with { Code = code, UpdatedAt = updatedAt };

    private static Guid Id(EditorTestHost host, string title) =>
        host.QuizService.Quizzes.Values.Single(quiz => quiz.Title == title).Id;

    private static LibraryFolderNodeViewModel Folder(LibraryWorkspaceViewModel workspace) =>
        workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single();

    private static LibraryItemNodeViewModel RootItem(LibraryWorkspaceViewModel workspace, string title) =>
        workspace.TreeRoots.OfType<LibraryItemNodeViewModel>().Single(item => item.DisplayTitle == title);

    private static List<string> RootTitles(LibraryWorkspaceViewModel workspace) =>
        workspace.TreeRoots.OfType<LibraryItemNodeViewModel>().Select(item => item.DisplayTitle).ToList();

    private static LibraryItemNodeViewModel VisibleItem(LibraryWorkspaceViewModel workspace, string title) =>
        VisibleItems(workspace).Single(item => item.DisplayTitle == title);

    private static List<string> VisibleItemTitles(LibraryWorkspaceViewModel workspace) =>
        VisibleItems(workspace).Select(item => item.DisplayTitle).ToList();

    private static IEnumerable<LibraryItemNodeViewModel> VisibleItems(LibraryWorkspaceViewModel workspace) =>
        workspace.TreeRoots.SelectMany(root => root switch
        {
            ILibraryGroupNode group => group.Items,
            LibraryItemNodeViewModel item => [item],
            _ => []
        });
}
