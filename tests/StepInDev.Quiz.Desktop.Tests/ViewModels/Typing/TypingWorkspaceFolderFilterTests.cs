using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TypingWorkspaceFolderFilterTests
{
    [Test]
    public async Task LanguageFilter_KeepsCustomFoldersVisibleWithFilteredCounts()
    {
        using var host = new EditorTestHost();
        var schoolId = Guid.NewGuid();
        var emptyId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(schoolId, "Школа", DateTimeOffset.UtcNow));
        host.TypingFolders.Seed(new TypingFolderSummary(emptyId, "Пустая", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Кот", "Кот сидит на окне.", folderId: schoolId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        workspace.FilterEnCommand.Execute(null);

        var school = Folder(workspace, "Школа");
        var empty = Folder(workspace, "Пустая");
        Assert.That(school.ItemCount, Is.EqualTo(0));
        Assert.That(empty.ItemCount, Is.EqualTo(0));
        Assert.That(workspace.CustomItemCount, Is.EqualTo(0));
        Assert.That(workspace.ShowCustomEmptyState, Is.False);
        Assert.That(CustomTexts(workspace), Is.Empty);

        workspace.FilterRuCommand.Execute(null);

        Assert.That(Folder(workspace, "Школа").ItemCount, Is.EqualTo(1));
        Assert.That(Folder(workspace, "Пустая").ItemCount, Is.EqualTo(0));
    }

    [Test]
    public async Task LanguageFilter_KeepsSelectedFolderAcrossFilterSwitches()
    {
        using var host = new EditorTestHost();
        var schoolId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(schoolId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Кот", "Кот сидит на окне.", folderId: schoolId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.SelectedNode = workspace.FindFolderNode(schoolId);

        workspace.FilterEnCommand.Execute(null);

        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingFolderNodeViewModel>());
        Assert.That(((TypingFolderNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(schoolId));
        Assert.That(workspace.IsFolderSelected, Is.True);
    }

    [Test]
    public async Task NewFolder_WhileLanguageFiltered_StaysVisibleIsSelectedAndAcceptsNewText()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.FilterEnCommand.Execute(null);
        workspace.PromptTextAsync = (_, _, _, _) => Task.FromResult<string?>("6А");

        await workspace.NewFolderCommand.ExecuteAsync(null);

        var folder = Folder(workspace, "6А");
        Assert.That(folder.ItemCount, Is.EqualTo(0));
        Assert.That(workspace.SelectedNode, Is.SameAs(folder));
        Assert.That(workspace.SelectedLanguageFilter, Is.EqualTo(TypingLanguage.En));

        await workspace.NewTextCommand.ExecuteAsync(null);
        await WaitForEditor(workspace);

        var created = host.TypingTexts.Items.Values.Single();
        Assert.That(created.Language, Is.EqualTo(TypingLanguage.En));
        Assert.That(created.FolderId, Is.EqualTo(folder.Id));
        Assert.That(Folder(workspace, "6А").ItemCount, Is.EqualTo(1));
        Assert.That(workspace.FindCustomNode(created.Id), Is.Not.Null);
    }

    [Test]
    public async Task Search_StillHidesNonMatchingFoldersEvenWhenLanguageFiltered()
    {
        using var host = new EditorTestHost();
        var schoolId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(schoolId, "Школа", DateTimeOffset.UtcNow));
        host.TypingFolders.Seed(new TypingFolderSummary(Guid.NewGuid(), "Пустая", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Кот", "Кот сидит на окне.", folderId: schoolId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.FilterEnCommand.Execute(null);

        workspace.SearchText = "house";

        Assert.That(workspace.CustomNodes.OfType<TypingFolderNodeViewModel>().Select(node => node.Name), Is.Empty);

        workspace.ClearSearchCommand.Execute(null);

        Assert.That(Folder(workspace, "Школа").ItemCount, Is.EqualTo(0));
        Assert.That(Folder(workspace, "Пустая").ItemCount, Is.EqualTo(0));
    }

    [Test]
    public async Task NewFolder_WhileSearching_ClearsSearchWhenHiddenAndSelectsNewFolder()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.FilterEnCommand.Execute(null);
        workspace.SearchText = "house";
        workspace.PromptTextAsync = (_, _, _, _) => Task.FromResult<string?>("6А");

        await workspace.NewFolderCommand.ExecuteAsync(null);

        Assert.That(workspace.SearchText, Is.Empty);
        Assert.That(workspace.SelectedLanguageFilter, Is.EqualTo(TypingLanguage.En));
        var folder = Folder(workspace, "6А");
        Assert.That(workspace.SelectedNode, Is.SameAs(folder));
    }

    [Test]
    public async Task RenameFolder_WhileSearching_ClearsSearchWhenNewNameNoLongerMatches()
    {
        using var host = new EditorTestHost();
        var schoolId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(schoolId, "Школа", DateTimeOffset.UtcNow));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.SearchText = "Школа";
        workspace.SelectedNode = workspace.FindFolderNode(schoolId);
        workspace.PromptTextAsync = (_, _, _, _) => Task.FromResult<string?>("Лицей");

        await workspace.RenameFolderCommand.ExecuteAsync(null);

        Assert.That(workspace.SearchText, Is.Empty);
        var folder = Folder(workspace, "Лицей");
        Assert.That(workspace.SelectedNode, Is.SameAs(folder));
    }

    private static TypingFolderNodeViewModel Folder(TypingWorkspaceViewModel workspace, string name) =>
        workspace.CustomNodes.OfType<TypingFolderNodeViewModel>().Single(node => node.Name == name);

    private static IEnumerable<TypingCustomTextNodeViewModel> CustomTexts(TypingWorkspaceViewModel workspace) =>
        TypingWorkspaceLibrary.EnumerateAll(workspace.CustomNodes).OfType<TypingCustomTextNodeViewModel>();

    private static TypingTextDetails Details(
        Guid id,
        string title,
        string body,
        TypingLanguage language = TypingLanguage.Ru,
        Guid? folderId = null) =>
        new(id, title, language, body, "AAAAAA", folderId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

    private static async Task WaitForEditor(TypingWorkspaceViewModel workspace)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (workspace.SelectedRightPane is TypingTextEditorViewModel)
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail("Редактор текста не открылся.");
    }
}
