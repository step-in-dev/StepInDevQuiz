using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class CrosswordWorkspaceViewModelTests
{
    private static readonly string[] ExpectedReorderedTitles = ["Beta", "Zebra"];

    [Test]
    public async Task TitleChange_ReordersRootCrosswordAndAutosaves()
    {
        var alpha = CrosswordFixtures.Details("Alpha");
        var beta = CrosswordFixtures.Details("Beta");
        using var host = new EditorTestHost();
        host.CrosswordService.Seed(alpha);
        host.CrosswordService.Seed(beta);
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();

        var details = new CrosswordDetailsViewModel(host.Shell, workspace, alpha);
        workspace.AttachDetailsForTests(details);
        var alphaNode = workspace.TreeRoots.OfType<CrosswordNodeViewModel>().Single(node => node.Id == alpha.Id);
        await workspace.SelectNodeAsync(alphaNode);
        details.Title = "Zebra";

        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saving));
        Assert.That(
            workspace.TreeRoots.OfType<CrosswordNodeViewModel>().Select(node => node.DisplayTitle).ToList(),
            Is.EqualTo(ExpectedReorderedTitles));
        Assert.That(workspace.SelectedNode, Is.SameAs(alphaNode));

        await workspace.EnsureCurrentSavedAsync();
        Assert.That(host.CrosswordService.RenameCallCount, Is.EqualTo(1));
        Assert.That(host.CrosswordService.LastRenamedTitle, Is.EqualTo("Zebra"));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
        Assert.That(host.Shell.SaveStatusText, Is.EqualTo("Сохранено"));
    }

    [Test]
    public async Task ResolveTargetFolderId_UsesSelectedFolderForCreate()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        host.CrosswordFolders.Seed(new CrosswordFolderSummary(folderId, "Папка", DateTimeOffset.UtcNow));
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();

        var folder = workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single();
        workspace.SetSelectedNodes([folder]);

        Assert.That(workspace.GetTargetFolderId(), Is.EqualTo(folderId));
    }

    [Test]
    public async Task GetDeleteSet_FolderOmitsNestedItems()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        host.CrosswordFolders.Seed(new CrosswordFolderSummary(folderId, "Папка", DateTimeOffset.UtcNow));
        host.CrosswordService.Seed(CrosswordFixtures.Details("Вложенный", folderId));
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();

        var folder = workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single();
        workspace.SetSelectedNodes([folder]);

        var (folderIds, itemIds) = workspace.GetDeleteSet();
        Assert.That(folderIds, Is.EqualTo(new[] { folderId }));
        Assert.That(itemIds, Is.Empty);
    }

    [Test]
    public async Task EditCrossword_UpdatesExistingAndReloadsDetails()
    {
        var details = CrosswordFixtures.Details("Информатика", layout: CrosswordFixtures.CatAndCurrent());
        using var host = new EditorTestHost();
        host.CrosswordService.Seed(details);
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();
        var node = workspace.TreeRoots.OfType<CrosswordNodeViewModel>().Single();
        workspace.SetSelectedNodes([node]);

        workspace.ShowCrosswordWindowAsync = async (_, existing) =>
        {
            Assert.That(existing!.Id, Is.EqualTo(details.Id));
            var editor = new CrosswordViewModel(host.Shell, existing.FolderId, () => new Random(1), existing);
            editor.InputText = editor.InputText.Replace("животное", "домашнее животное", StringComparison.Ordinal);
            await editor.SaveCommand.ExecuteAsync(null);
            return editor.SavedId;
        };

        await workspace.EditCrosswordCommand.ExecuteAsync(null);

        Assert.That(host.CrosswordService.CreateCallCount, Is.EqualTo(0));
        Assert.That(host.CrosswordService.UpdateCallCount, Is.EqualTo(1));
        Assert.That(host.CrosswordService.LastUpdatedId, Is.EqualTo(details.Id));
        Assert.That(workspace.SelectedDetails, Is.Not.Null);
        Assert.That(workspace.SelectedDetails!.Id, Is.EqualTo(details.Id));
        Assert.That(workspace.SelectedDetails.Layout.Across[0].Clue, Is.EqualTo("домашнее животное"));
    }

    [Test]
    public async Task EditCrossword_Cancel_DoesNotUpdate()
    {
        var details = CrosswordFixtures.Details("Информатика", layout: CrosswordFixtures.CatAndCurrent());
        using var host = new EditorTestHost();
        host.CrosswordService.Seed(details);
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();
        workspace.AttachDetailsForTests(new CrosswordDetailsViewModel(host.Shell, workspace, details));
        var node = workspace.TreeRoots.OfType<CrosswordNodeViewModel>().Single();
        workspace.SetSelectedNodes([node]);
        workspace.ShowCrosswordWindowAsync = (_, _) => Task.FromResult<Guid?>(null);

        await workspace.EditCrosswordCommand.ExecuteAsync(null);

        Assert.That(host.CrosswordService.UpdateCallCount, Is.EqualTo(0));
        Assert.That(workspace.SelectedDetails, Is.Not.Null);
        Assert.That(workspace.SelectedDetails!.Id, Is.EqualTo(details.Id));
        Assert.That(workspace.SelectedDetails.Layout.Across[0].Clue, Is.EqualTo("животное"));
    }

    [Test]
    public async Task SwitchingSections_FlushesPendingTitleSave()
    {
        var crossword = CrosswordFixtures.Details("Старое");
        using var host = new EditorTestHost();
        host.CrosswordService.Seed(crossword);
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();
        var details = new CrosswordDetailsViewModel(host.Shell, workspace, crossword);
        workspace.AttachDetailsForTests(details);
        host.Shell.SelectedSection = WorkspaceSection.Crosswords;
        host.Shell.CurrentPage = workspace;

        details.Title = "Новое";
        await host.Shell.SelectSectionAsync(WorkspaceSection.Quizzes);

        Assert.That(host.CrosswordService.RenameCallCount, Is.EqualTo(1));
        Assert.That(host.CrosswordService.LastRenamedTitle, Is.EqualTo("Новое"));
        Assert.That(host.Shell.CurrentPage, Is.SameAs(host.Shell.QuizWorkspace));
    }

    [Test]
    public async Task FailedTitleSave_DoesNotSwitchSection()
    {
        var crossword = CrosswordFixtures.Details("Старое");
        using var host = new EditorTestHost();
        host.CrosswordService.Seed(crossword);
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();
        var details = new CrosswordDetailsViewModel(host.Shell, workspace, crossword);
        workspace.AttachDetailsForTests(details);
        host.Shell.SelectedSection = WorkspaceSection.Crosswords;
        host.Shell.CurrentPage = workspace;
        host.CrosswordService.FailNextRenameCount = 1;

        details.Title = "Новое";
        await host.Shell.SelectSectionAsync(WorkspaceSection.Quizzes);

        Assert.That(host.Shell.CurrentPage, Is.SameAs(workspace));
        Assert.That(host.Shell.SelectedSection, Is.EqualTo(WorkspaceSection.Crosswords));
        Assert.That(
            workspace.TreeRoots.OfType<CrosswordNodeViewModel>().Single().DisplayTitle,
            Is.EqualTo("Старое"));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
    }

    [Test]
    public async Task TypingDuringInFlightRename_FlushKeepsLatestTitle()
    {
        var crossword = CrosswordFixtures.Details("Старое");
        using var host = new EditorTestHost();
        host.CrosswordService.Seed(crossword);
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();
        var details = new CrosswordDetailsViewModel(host.Shell, workspace, crossword);
        workspace.AttachDetailsForTests(details);

        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var hold = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        host.CrosswordService.RenameEntered = entered;
        host.CrosswordService.HoldRename = hold;

        details.Title = "Алгебра";
        await entered.Task;
        host.CrosswordService.RenameEntered = null;
        host.CrosswordService.HoldRename = null;
        details.Title = "Алгебра 7";
        hold.SetResult(true);

        await workspace.EnsureCurrentSavedAsync();

        Assert.That(host.CrosswordService.Items[crossword.Id].Title, Is.EqualTo("Алгебра 7"));
        Assert.That(host.CrosswordService.LastRenamedTitle, Is.EqualTo("Алгебра 7"));
    }

    [Test]
    public async Task FailedRename_RevertsTreeTitle()
    {
        var crossword = CrosswordFixtures.Details("Старое");
        using var host = new EditorTestHost();
        host.CrosswordService.Seed(crossword);
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();
        var details = new CrosswordDetailsViewModel(host.Shell, workspace, crossword);
        workspace.AttachDetailsForTests(details);
        host.CrosswordService.FailNextRenameCount = 1;

        details.Title = "Новое";
        var ex = Assert.ThrowsAsync<QuizSaveException>(() => workspace.EnsureCurrentSavedAsync());

        Assert.That(ex, Is.Not.Null);
        Assert.That(
            workspace.TreeRoots.OfType<CrosswordNodeViewModel>().Single().DisplayTitle,
            Is.EqualTo("Старое"));
        Assert.That(host.CrosswordService.Items[crossword.Id].Title, Is.EqualTo("Старое"));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Shell.IsSaveFailed, Is.True);
    }

    [Test]
    public async Task SlowGetById_DoesNotReplaceNewerSelection()
    {
        var first = CrosswordFixtures.Details("Первый");
        var second = CrosswordFixtures.Details("Второй");
        using var host = new EditorTestHost();
        host.CrosswordService.Seed(first);
        host.CrosswordService.Seed(second);
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();

        var nodeFirst = workspace.TreeRoots.OfType<CrosswordNodeViewModel>().Single(node => node.Id == first.Id);
        var nodeSecond = workspace.TreeRoots.OfType<CrosswordNodeViewModel>().Single(node => node.Id == second.Id);

        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        host.CrosswordService.GetByIdEntered = entered;
        host.CrosswordService.GetByIdGates[first.Id] = gate;

        var openingFirst = workspace.SelectNodeAsync(nodeFirst);
        await entered.Task;
        host.CrosswordService.GetByIdEntered = null;

        var openingSecond = workspace.SelectNodeAsync(nodeSecond);
        await openingSecond;

        gate.SetResult(true);
        await openingFirst;

        Assert.That(workspace.SelectedDetails, Is.Not.Null);
        Assert.That(workspace.SelectedDetails!.Id, Is.EqualTo(second.Id));
        Assert.That(workspace.SelectedDetails.Title, Is.EqualTo("Второй"));
    }

    [Test]
    public async Task ToggleFolder_WritesOnlyCrosswordCollapsedFolderIds()
    {
        var collapsedId = Guid.NewGuid();
        var expandedId = Guid.NewGuid();
        var quizId = Guid.NewGuid();
        using var host = new EditorTestHost();
        host.CrosswordFolders.Seed(new CrosswordFolderSummary(collapsedId, "Свёрнутая", DateTimeOffset.UtcNow));
        host.CrosswordFolders.Seed(new CrosswordFolderSummary(expandedId, "Открытая", DateTimeOffset.UtcNow));
        await host.UiPreferences.Save(UiPreferences.Empty with
        {
            Port = 12345,
            QuizCollapsedFolderIds = [quizId],
            CrosswordCollapsedFolderIds = [collapsedId]
        });
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();

        workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single(folder => folder.Id == expandedId)
            .IsExpanded = false;

        var preferences = await host.UiPreferences.Load();
        Assert.That(preferences.CrosswordCollapsedFolderIds, Is.EquivalentTo(new[] { collapsedId, expandedId }));
        Assert.That(preferences.QuizCollapsedFolderIds, Is.EqualTo(new[] { quizId }));
        Assert.That(preferences.Port, Is.EqualTo(12345));
    }

    [Test]
    public async Task EmptyLibrary_ShowsCustomEmptyStateUntilItemFolderOrSearchIsPresent()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();

        Assert.That(workspace.HasBuiltInCatalog, Is.False);
        Assert.That(workspace.ShowCustomEmptyState, Is.True);

        workspace.SearchText = "алгоритм";
        Assert.That(workspace.ShowCustomEmptyState, Is.False);

        workspace.SearchText = string.Empty;
        Assert.That(workspace.ShowCustomEmptyState, Is.True);

        host.CrosswordService.Seed(CrosswordFixtures.Details("Информатика"));
        await workspace.LoadAsync();
        Assert.That(workspace.ShowCustomEmptyState, Is.False);
    }

    [Test]
    public async Task EmptyLibrary_FolderAloneHidesCustomEmptyState()
    {
        using var host = new EditorTestHost();
        host.CrosswordFolders.Seed(new CrosswordFolderSummary(Guid.NewGuid(), "6 класс", DateTimeOffset.UtcNow));
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();

        Assert.That(workspace.ShowCustomEmptyState, Is.False);
    }

    [Test]
    public async Task OpenPacksReleasesCommand_OpensReleasesUrl_ForQuizzesAndCrosswords()
    {
        using var host = new EditorTestHost();
        var opened = new List<string>();
        host.Shell.QuizWorkspace.OpenUriAsync = url =>
        {
            opened.Add(url);
            return Task.CompletedTask;
        };
        host.Shell.CrosswordWorkspace.OpenUriAsync = url =>
        {
            opened.Add(url);
            return Task.CompletedTask;
        };

        await host.Shell.QuizWorkspace.OpenPacksReleasesCommand.ExecuteAsync(null);
        await host.Shell.CrosswordWorkspace.OpenPacksReleasesCommand.ExecuteAsync(null);

        Assert.That(
            opened,
            Is.EqualTo(new[]
            {
                LibraryWorkspaceViewModel.PacksReleasesUrl,
                LibraryWorkspaceViewModel.PacksReleasesUrl
            }));
    }

    [Test]
    public async Task OpenPacksReleasesCommand_WhenLaunchFails_NotifiesError()
    {
        using var host = new EditorTestHost();
        host.Shell.CrosswordWorkspace.OpenUriAsync = _ => throw new InvalidOperationException("Нет браузера");

        await host.Shell.CrosswordWorkspace.OpenPacksReleasesCommand.ExecuteAsync(null);

        var errors = host.Notifier.Errors.ToList();
        Assert.That(errors, Has.Count.EqualTo(1));
        Assert.That(errors[0], Does.Contain("Нет браузера"));
    }
}
