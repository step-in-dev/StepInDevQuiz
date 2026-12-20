using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class LibraryDateGroupingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.FromHours(3));
    private static readonly Guid GeometryId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AlgebraId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [TestCase(0, 1, LibraryDateBucket.Today, "Сегодня")]
    [TestCase(0, 0, LibraryDateBucket.Today, "Сегодня")]
    [TestCase(-1, 0, LibraryDateBucket.Yesterday, "Вчера")]
    [TestCase(-1, 23, LibraryDateBucket.Yesterday, "Вчера")]
    [TestCase(-2, 12, LibraryDateBucket.Last7Days, "За последние 7 дней")]
    [TestCase(-7, 12, LibraryDateBucket.Last7Days, "За последние 7 дней")]
    [TestCase(-8, 12, LibraryDateBucket.Last30Days, "За последние 30 дней")]
    [TestCase(-30, 12, LibraryDateBucket.Last30Days, "За последние 30 дней")]
    [TestCase(-31, 12, LibraryDateBucket.Older, "Ранее")]
    [TestCase(-400, 12, LibraryDateBucket.Older, "Ранее")]
    public void Classify_LocalCalendarBoundaries(
        int daysOffset,
        int hour,
        LibraryDateBucket expected,
        string displayName)
    {
        var timestamp = new DateTimeOffset(
            Now.Date.AddDays(daysOffset).AddHours(hour),
            Now.Offset);

        Assert.That(LibraryDateBucketClassifier.Classify(timestamp, Now), Is.EqualTo(expected));
        Assert.That(LibraryDateBucketClassifier.DisplayName(expected), Is.EqualTo(displayName));
    }

    [Test]
    public void Classify_FutureTimestamp_IsToday()
    {
        Assert.That(
            LibraryDateBucketClassifier.Classify(Now.AddHours(1), Now),
            Is.EqualTo(LibraryDateBucket.Today));
    }

    [Test]
    public void Classify_UsesNowOffset_NotHostLocalTime()
    {
        // 00:30 +03 on the same calendar day as noon +03 must stay «Сегодня» even under TZ=UTC.
        var early = new DateTimeOffset(Now.Date.AddMinutes(30), Now.Offset);
        Assert.That(LibraryDateBucketClassifier.Classify(early, Now), Is.EqualTo(LibraryDateBucket.Today));
    }

    [Test]
    public void Classify_Null_IsNeverTaken()
    {
        Assert.That(LibraryDateBucketClassifier.Classify(null, Now), Is.EqualTo(LibraryDateBucket.NeverTaken));
        Assert.That(LibraryDateBucketClassifier.DisplayName(LibraryDateBucket.NeverTaken), Is.EqualTo("Не проводились"));
    }

    [Test]
    public async Task UpdatedNewest_FlattensFoldersIntoDateGroups()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;

        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        Assert.That(host.Workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>(), Is.Empty);
        Assert.That(
            host.Workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>().Select(group => group.Name).ToList(),
            Is.EqualTo(["Сегодня", "Вчера", "За последние 7 дней", "За последние 30 дней", "Ранее"]));
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Today), Is.EqualTo(["Корневой сегодня", "Свежий"]));
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Yesterday), Is.EqualTo(["Вчерашний"]));
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Last7Days), Is.EqualTo(["Недельный"]));
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Last30Days), Is.EqualTo(["Месячный"]));
        Assert.That(
            TitlesIn(host.Workspace, LibraryDateBucket.Older),
            Is.EqualTo(["Старый B", "Открытый тест", "Старый A"]));
        Assert.That(host.Workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>()
            .Any(group => group.Bucket == LibraryDateBucket.NeverTaken), Is.False);
    }

    [Test]
    public async Task Search_ByFolderName_FindsItemsInDateBuckets()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        DateGroup(host.Workspace, LibraryDateBucket.Today).IsExpanded = false;

        host.Workspace.SearchText = "Геометр";

        Assert.That(
            host.Workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>().Select(group => group.Name).ToList(),
            Is.EqualTo(["Сегодня", "За последние 7 дней"]));
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Today), Is.EqualTo(["Свежий"]));
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Last7Days), Is.EqualTo(["Недельный"]));
        Assert.That(DateGroup(host.Workspace, LibraryDateBucket.Today).IsExpanded, Is.True);

        host.Workspace.ClearSearchCommand.Execute(null);

        Assert.That(DateGroup(host.Workspace, LibraryDateBucket.Today).IsExpanded, Is.False);
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Yesterday), Is.EqualTo(["Вчерашний"]));
    }

    [Test]
    public async Task SortChange_WhileSearching_DoesNotRestorePriorDateCollapse()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        DateGroup(host.Workspace, LibraryDateBucket.Today).IsExpanded = false;

        host.Workspace.SearchText = "Свеж";
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.LastAttemptNewest);
        host.Workspace.ClearSearchCommand.Execute(null);
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        Assert.That(DateGroup(host.Workspace, LibraryDateBucket.Today).IsExpanded, Is.True);
    }

    [Test]
    public async Task DateGroupSelection_FallsBackToOpenedItem_WhenBucketDisappears()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        var older = DateGroup(host.Workspace, LibraryDateBucket.Older);
        host.Workspace.SelectedNode = older;
        host.Workspace.SetSelectedNodes([older]);

        // Empty «Ранее» by moving its last distinct items into «Сегодня».
        foreach (var title in TitlesIn(host.Workspace, LibraryDateBucket.Older).ToList())
        {
            host.Workspace.MarkQuizSaved(Item(host.Workspace, title).Id);
        }

        Assert.That(
            host.Workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>()
                .Any(group => group.Bucket == LibraryDateBucket.Older),
            Is.False);
        Assert.That(
            host.Workspace.SelectedNode,
            Is.InstanceOf<LibraryItemNodeViewModel>()
                .And.Property(nameof(LibraryItemNodeViewModel.Id)).EqualTo(host.Editor.Id));
    }

    [Test]
    public async Task Search_ByTitleAndJoinCode_FindsItemsInDateBuckets()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        host.Workspace.SearchText = "Недельн";
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Last7Days), Is.EqualTo(["Недельный"]));
        Assert.That(
            host.Workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>().ToList(),
            Has.Count.EqualTo(1));

        host.Workspace.SearchText = "aaaa2b";
        Assert.That(VisibleItemTitles(host.Workspace), Does.Contain("Корневой сегодня"));
        Assert.That(VisibleItemTitles(host.Workspace), Does.Contain("Недельный"));
    }

    [Test]
    public async Task SelectQuiz_ExpandsCollapsedDateGroup_AndKeepsItAfterSearch()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        DateGroup(host.Workspace, LibraryDateBucket.Today).IsExpanded = false;

        await host.Workspace.SelectQuizAsync(Id(host, "Свежий"));

        Assert.That(DateGroup(host.Workspace, LibraryDateBucket.Today).IsExpanded, Is.True);
        Assert.That(
            host.Workspace.SelectedNode,
            Is.InstanceOf<LibraryItemNodeViewModel>()
                .And.Property(nameof(LibraryItemNodeViewModel.DisplayTitle)).EqualTo("Свежий"));

        host.Workspace.SearchText = "Свеж";
        Assert.That(DateGroup(host.Workspace, LibraryDateBucket.Today).IsExpanded, Is.True);
        host.Workspace.ClearSearchCommand.Execute(null);

        Assert.That(DateGroup(host.Workspace, LibraryDateBucket.Today).IsExpanded, Is.True);
    }

    [Test]
    public async Task ToolTips_ShowFolderOnlyInDateGroupedView()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        var folderItem = Item(host.Workspace, "Свежий");
        var rootItem = Item(host.Workspace, "Корневой сегодня");
        Assert.That(folderItem.ToolTipText, Does.Not.Contain("Папка:"));

        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        Assert.That(Item(host.Workspace, "Свежий").ToolTipText, Does.Contain("Папка: Геометрия"));
        Assert.That(Item(host.Workspace, "Корневой сегодня").ToolTipText, Does.Not.Contain("Папка:"));

        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.Title);

        Assert.That(Item(host.Workspace, "Свежий").ToolTipText, Does.Not.Contain("Папка:"));
        Assert.That(rootItem.ToolTipText, Does.Not.Contain("Папка:"));
    }

    [Test]
    public async Task FolderCollapse_SurvivesDateGroupedRoundTrip()
    {
        using var host = CreateHost();
        await host.UiPreferences.Save(UiPreferences.Empty with { QuizCollapsedFolderIds = [GeometryId] });
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        Assert.That(Folder(host.Workspace, "Геометрия").IsExpanded, Is.False);

        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        DateGroup(host.Workspace, LibraryDateBucket.Older).IsExpanded = false;
        host.Workspace.MarkQuizSaved(Id(host, "Старый A"));
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.EqualTo(new[] { GeometryId }));

        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.Title);

        Assert.That(Folder(host.Workspace, "Геометрия").IsExpanded, Is.False);
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.EqualTo(new[] { GeometryId }));
    }

    [Test]
    public async Task DirtyQuizSwitch_InDateGroupedSort_OpensClickedQuiz()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        var firstId = Id(host, "Открытый тест");
        var secondId = Id(host, "Свежий");
        await host.Workspace.SelectQuizAsync(firstId);
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        host.Workspace.SelectedEditor!.Title = "Правка при переключении";
        var second = Item(host.Workspace, "Свежий");
        host.Workspace.SelectedNode = second;
        host.Workspace.SetSelectedNodes([second]);

        await WaitUntilAsync(() => host.Workspace.SelectedEditor?.Id == secondId);

        Assert.That(host.Workspace.SelectedEditor.Id, Is.EqualTo(secondId));
        Assert.That(
            host.Workspace.SelectedNode,
            Is.InstanceOf<LibraryItemNodeViewModel>()
                .And.Property(nameof(LibraryItemNodeViewModel.Id)).EqualTo(secondId));
        Assert.That(host.QuizService.Quizzes[firstId].Title, Is.EqualTo("Правка при переключении"));
    }

    [Test]
    public async Task Save_MovesItemFromOlderIntoToday()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        var node = (QuizNodeViewModel)Item(host.Workspace, "Старый A");
        host.Workspace.SelectedNode = node;
        host.Workspace.SetSelectedNodes([node]);

        var olderBefore = DateGroup(host.Workspace, LibraryDateBucket.Older).ItemCount;
        var todayBefore = DateGroup(host.Workspace, LibraryDateBucket.Today).ItemCount;
        host.Workspace.MarkQuizSaved(node.Id);

        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Today), Does.Contain("Старый A"));
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Older), Does.Not.Contain("Старый A"));
        Assert.That(DateGroup(host.Workspace, LibraryDateBucket.Today).ItemCount, Is.EqualTo(todayBefore + 1));
        Assert.That(DateGroup(host.Workspace, LibraryDateBucket.Older).ItemCount, Is.EqualTo(olderBefore - 1));
        Assert.That(host.Workspace.SelectedNode, Is.SameAs(node));
    }

    [Test]
    public async Task LastAttempt_MovesBetweenNeverTakenAndToday()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.LastAttemptNewest);

        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.NeverTaken), Does.Contain("Корневой сегодня"));

        host.Workspace.SyncQuizLastAttemptAt(Id(host, "Корневой сегодня"), Now);
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Today), Does.Contain("Корневой сегодня"));
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.NeverTaken), Does.Not.Contain("Корневой сегодня"));

        host.Workspace.SyncQuizLastAttemptAt(Id(host, "Корневой сегодня"), null);
        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.NeverTaken), Does.Contain("Корневой сегодня"));
    }

    [Test]
    public async Task DateGroupSelection_DisablesFolderActions()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        var group = DateGroup(host.Workspace, LibraryDateBucket.Today);
        host.Workspace.SelectedNode = group;
        host.Workspace.SetSelectedNodes([group]);

        Assert.That(host.Workspace.RenameFolderCommand.CanExecute(null), Is.False);
        Assert.That(host.Workspace.DeleteSelectedCommand.CanExecute(null), Is.False);
        Assert.That(host.Workspace.ExportPackageCommand.CanExecute(null), Is.False);
        Assert.That(host.Workspace.GetTargetFolderId(), Is.Null);
    }

    [Test]
    public async Task NewFolder_WhileDateGrouped_SwitchesBackToTitle()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        host.Workspace.PromptTextAsync = (_, _, _, _) => Task.FromResult<string?>("Новая");

        await host.Workspace.NewFolderCommand.ExecuteAsync(null);

        Assert.That(host.Workspace.SortOrder, Is.EqualTo(LibrarySortOrder.Title));
        Assert.That((await host.UiPreferences.Load()).QuizSortOrder, Is.EqualTo(LibrarySortOrder.Title));
        Assert.That(
            host.Workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Select(folder => folder.Name),
            Does.Contain("Новая"));
        Assert.That(host.Workspace.SelectedNode, Is.InstanceOf<LibraryFolderNodeViewModel>());
        Assert.That(((LibraryFolderNodeViewModel)host.Workspace.SelectedNode!).Name, Is.EqualTo("Новая"));
    }

    [Test]
    public async Task FolderClick_SavesTheOpenQuizDraft()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        await host.Workspace.SelectQuizAsync(host.Editor.Id);
        var editor = host.Workspace.SelectedEditor!;
        editor.Title = "Черновик папки";
        var savesBefore = host.QuizService.SaveCallCount;

        host.Workspace.SelectedNode = Folder(host.Workspace, "Геометрия");
        await WaitUntilAsync(() => host.QuizService.Quizzes[host.Editor.Id].Title == "Черновик папки");

        Assert.That(host.QuizService.SaveCallCount, Is.GreaterThan(savesBefore));
        Assert.That(host.Workspace.SelectedNode, Is.InstanceOf<LibraryFolderNodeViewModel>());
        Assert.That(editor.Title, Is.EqualTo("Черновик папки"));
    }

    [Test]
    public async Task MoveItemByDrag_WhileDateGrouped_IsNoOp()
    {
        using var host = CreateHost();
        await host.Workspace.LoadAsync();
        host.Workspace.NowProvider = () => Now;
        var itemId = Id(host, "Корневой сегодня");
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);
        Assert.That(host.Workspace.ShowsDateGroups, Is.True);
        Assert.That(Item(host.Workspace, "Корневой сегодня").FolderId, Is.Null);

        await host.Workspace.MoveItemByDragAsync(itemId, GeometryId);

        Assert.That(host.QuizService.MoveToFolderCallCount, Is.Zero);
        Assert.That(host.QuizService.GetFolderId(itemId), Is.Null);
        Assert.That(Item(host.Workspace, "Корневой сегодня").FolderId, Is.Null);
    }

    [Test]
    public async Task ToolTipDates_UseNowOffset_MatchingDateBuckets()
    {
        // Same DST-edge instant as FormatFullDateTime_UsesDisplayOffset_MatchingDateBucketCalendar.
        var now = new DateTimeOffset(2025, 3, 10, 12, 0, 0, TimeSpan.FromHours(-4));
        var edge = new DateTimeOffset(2025, 3, 9, 23, 30, 0, TimeSpan.FromHours(-5));
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Открытый") with { UpdatedAt = now.AddDays(-40) });
        host.QuizService.Seed(QuizContentFixtures.EmptyQuiz("Край") with { UpdatedAt = edge, Code = "EDGE01" });
        host.Workspace.NowProvider = () => now;
        await host.Workspace.LoadAsync();
        host.Workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        Assert.That(TitlesIn(host.Workspace, LibraryDateBucket.Today), Is.EqualTo(["Край"]));
        Assert.That(Item(host.Workspace, "Край").ToolTipText, Does.Contain("Изменён: 10.03.2025 00:30"));
    }

    [Test]
    public async Task Crosswords_DateGrouping_ShowsFolderToolTipsAndPreservesCollapse()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var folderId = Guid.NewGuid();
        host.CrosswordFolders.Seed(new CrosswordFolderSummary(folderId, "Биология", Now));
        host.CrosswordService.Seed(Crossword("Кот", "CAT001", Now, folderId));
        host.CrosswordService.Seed(Crossword("Пёс", "DOG001", Now.AddDays(-40), folderId));
        host.CrosswordService.Seed(Crossword("Лев", "LION01", Now.AddDays(-1)));
        var workspace = host.Shell.CrosswordWorkspace;
        workspace.NowProvider = () => Now;
        await host.UiPreferences.Save(UiPreferences.Empty with { CrosswordCollapsedFolderIds = [folderId] });
        await workspace.LoadAsync();
        Assert.That(workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single().IsExpanded, Is.False);

        workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        Assert.That(Item(workspace, "Кот").ToolTipText, Does.Contain("Папка: Биология"));
        Assert.That(TitlesIn(workspace, LibraryDateBucket.Today), Is.EqualTo(["Кот"]));
        Assert.That(TitlesIn(workspace, LibraryDateBucket.Yesterday), Is.EqualTo(["Лев"]));
        Assert.That(TitlesIn(workspace, LibraryDateBucket.Older), Is.EqualTo(["Пёс"]));

        workspace.SetSortOrderCommand.Execute(LibrarySortOrder.Title);
        Assert.That(workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single().IsExpanded, Is.False);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("Condition was not met within 2 seconds.");
    }

    private static EditorTestHost CreateHost()
    {
        var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Открытый тест") with { UpdatedAt = Now.AddDays(-400) });
        host.Folders.Seed(new QuizFolderSummary(GeometryId, "Геометрия", Now));
        host.Folders.Seed(new QuizFolderSummary(AlgebraId, "Алгебра", Now));
        Seed(host, "Корневой сегодня", Now);
        Seed(host, "Свежий", Now, GeometryId);
        Seed(host, "Вчерашний", Now.AddDays(-1), AlgebraId);
        Seed(host, "Недельный", Now.AddDays(-5), GeometryId);
        Seed(host, "Месячный", Now.AddDays(-19));
        Seed(host, "Старый A", Now.AddDays(-400));
        Seed(host, "Старый B", Now.AddDays(-400).AddHours(1));
        return host;
    }

    private static void Seed(EditorTestHost host, string title, DateTimeOffset updatedAt, Guid? folderId = null)
    {
        var content = QuizContentFixtures.EmptyQuiz(title) with { UpdatedAt = updatedAt, Code = "AAAA2B" };
        host.QuizService.Seed(content, folderId);
    }

    private static CrosswordDetails Crossword(string title, string code, DateTimeOffset updatedAt, Guid? folderId = null) =>
        CrosswordFixtures.Details(title, folderId) with { Code = code, UpdatedAt = updatedAt };

    private static Guid Id(EditorTestHost host, string title) =>
        host.QuizService.Quizzes.Values.Single(quiz => quiz.Title == title).Id;

    private static LibraryFolderNodeViewModel Folder(LibraryWorkspaceViewModel workspace, string name) =>
        workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single(folder => folder.Name == name);

    private static LibraryDateGroupNodeViewModel DateGroup(LibraryWorkspaceViewModel workspace, LibraryDateBucket bucket) =>
        workspace.TreeRoots.OfType<LibraryDateGroupNodeViewModel>().Single(group => group.Bucket == bucket);

    private static List<string> TitlesIn(LibraryWorkspaceViewModel workspace, LibraryDateBucket bucket) =>
        DateGroup(workspace, bucket).Items.Select(item => item.DisplayTitle).ToList();

    private static LibraryItemNodeViewModel Item(LibraryWorkspaceViewModel workspace, string title) =>
        VisibleItems(workspace).Single(item => item.DisplayTitle == title);

    private static List<string> VisibleItemTitles(LibraryWorkspaceViewModel workspace) =>
        VisibleItems(workspace).Select(item => item.DisplayTitle).ToList();

    private static IEnumerable<LibraryItemNodeViewModel> VisibleItems(LibraryWorkspaceViewModel workspace) =>
        workspace.TreeRoots.SelectMany(ItemsOf);

    private static IEnumerable<LibraryItemNodeViewModel> ItemsOf(ViewModelBase root) => root switch
    {
        ILibraryGroupNode group => group.Items,
        LibraryItemNodeViewModel item => [item],
        _ => []
    };
}
