using StepInDev.Quiz.Application.Crosswords;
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
        details.Title = "Zebra";

        Assert.That(
            workspace.TreeRoots.OfType<CrosswordNodeViewModel>().Select(node => node.DisplayTitle).ToList(),
            Is.EqualTo(ExpectedReorderedTitles));
        Assert.That(workspace.SelectedNode, Is.InstanceOf<CrosswordNodeViewModel>());
        Assert.That(((CrosswordNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(alpha.Id));

        await workspace.EnsureCurrentSavedAsync();
        Assert.That(host.CrosswordService.RenameCallCount, Is.EqualTo(1));
        Assert.That(host.CrosswordService.LastRenamedTitle, Is.EqualTo("Zebra"));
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
    public void FormatWordsAndClues_WritesAcrossThenDown()
    {
        var text = CrosswordWorkspaceViewModel.FormatWordsAndClues(CrosswordFixtures.CatAndCurrent());

        Assert.That(text, Is.EqualTo("КОТ — животное" + Environment.NewLine + "ТОК — электричество"));
    }

    [Test]
    public async Task CopyWords_UsesLayoutText()
    {
        var details = CrosswordFixtures.Details("Информатика", layout: CrosswordFixtures.CatAndCurrent());
        using var host = new EditorTestHost();
        host.CrosswordService.Seed(details);
        var workspace = host.Shell.CrosswordWorkspace;
        await workspace.LoadAsync();
        workspace.AttachDetailsForTests(new CrosswordDetailsViewModel(host.Shell, workspace, details));
        var node = workspace.TreeRoots.OfType<CrosswordNodeViewModel>().Single();
        workspace.SetSelectedNodes([node]);

        string? copied = null;
        workspace.CopyTextAsync = text =>
        {
            copied = text;
            return Task.CompletedTask;
        };

        await workspace.CopyWordsCommand.ExecuteAsync(null);

        Assert.That(copied, Is.EqualTo(CrosswordWorkspaceViewModel.FormatWordsAndClues(details.Layout)));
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
}
