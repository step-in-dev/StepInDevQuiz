using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TypingWorkspaceViewModelTests
{
    [Test]
    public async Task Load_ShowsCustomAndBuiltInTexts()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;

        await workspace.LoadAsync();

        Assert.That(workspace.CatalogCode, Is.EqualTo(host.TypingCatalog.Settings.Code));
        Assert.That(workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().Any(node => node.Id == id), Is.True);
        Assert.That(workspace.BuiltInNodes.OfType<TypingBuiltInTextNodeViewModel>().Count(), Is.EqualTo(60));
    }

    [Test]
    public async Task LanguageFilter_HidesOtherLanguages()
    {
        using var host = new EditorTestHost();
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Кот", "Кот сидит на окне.", TypingLanguage.Ru));
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Cat", "The cat sits here.", TypingLanguage.En));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        workspace.FilterBeCommand.Execute(null);

        Assert.That(workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>(), Is.Empty);
        Assert.That(
            workspace.BuiltInNodes.OfType<TypingBuiltInTextNodeViewModel>().All(node => node.Language == TypingLanguage.Be),
            Is.True);
    }

    [Test]
    public async Task LanguageFilter_HidesRedundantLanguageBadgesAndGroupHeaders()
    {
        using var host = new EditorTestHost();
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Кот", "Кот сидит на окне.", TypingLanguage.Ru));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        Assert.That(
            workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().All(node => node.ShowLanguageBadge),
            Is.True);
        Assert.That(
            workspace.BuiltInNodes.OfType<TypingBuiltInGroupNodeViewModel>().Any(node => node.Title == "RU"),
            Is.True);

        workspace.FilterRuCommand.Execute(null);

        Assert.That(
            workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().All(node => !node.ShowLanguageBadge),
            Is.True);
        Assert.That(
            workspace.BuiltInNodes.OfType<TypingBuiltInTextNodeViewModel>().All(node => !node.ShowLanguageBadge),
            Is.True);
        Assert.That(
            workspace.BuiltInNodes.OfType<TypingBuiltInGroupNodeViewModel>().Any(node => node.Title == "RU"),
            Is.False);

        workspace.FilterAllCommand.Execute(null);

        Assert.That(
            workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().All(node => node.ShowLanguageBadge),
            Is.True);
        Assert.That(
            workspace.BuiltInNodes.OfType<TypingBuiltInTextNodeViewModel>().All(node => node.ShowLanguageBadge),
            Is.True);
        Assert.That(
            workspace.BuiltInNodes.OfType<TypingBuiltInGroupNodeViewModel>().Any(node => node.Title == "RU"),
            Is.True);
    }

    [Test]
    public async Task ClearSearch_RestoresFilteredNodes()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Кот", "Кот сидит на окне."));
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Дом", "Дом стоит у реки."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        workspace.SearchText = "Кот";
        Assert.That(workspace.HasSearchText, Is.True);
        Assert.That(workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().Select(node => node.Id), Is.EqualTo(new[] { id }));

        workspace.ClearSearchCommand.Execute(null);

        Assert.That(workspace.SearchText, Is.Empty);
        Assert.That(workspace.HasSearchText, Is.False);
        Assert.That(workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().Count(), Is.EqualTo(2));
    }

    [Test]
    public async Task SelectCatalog_OpensSettingsPane()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        await workspace.SelectCatalogCommand.ExecuteAsync(null);

        Assert.That(workspace.IsCatalogSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingCatalogSettingsViewModel>());
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;
        catalog.EnableEn = false;
        await catalog.SaveQuietAsync();
        Assert.That(host.TypingCatalog.UpdateCallCount, Is.GreaterThan(0));
        Assert.That(host.TypingCatalog.Settings.EnableEn, Is.False);
    }

    [Test]
    public async Task SearchByFolderName_ShowsTextsInThatFolder()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        var textId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(textId, "Кот", "Кот сидит на окне.", folderId: folderId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        workspace.SearchText = "Школа";

        Assert.That(workspace.CustomNodes.OfType<TypingFolderNodeViewModel>().Any(node => node.Name == "Школа"), Is.True);
        Assert.That(workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().Any(node => node.Id == textId), Is.True);
    }

    [Test]
    public async Task Autosave_KeepsTheSelectedCustomRow()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.SelectedNode = workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().Single(node => node.Id == id);
        await WaitForEditor(workspace, id);

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Title = "Кот на окне";
        await editor.SaveQuietAsync();

        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingCustomTextNodeViewModel>());
        Assert.That(((TypingCustomTextNodeViewModel)workspace.SelectedNode).Id, Is.EqualTo(id));
        Assert.That(workspace.IsCustomTextSelected, Is.True);
    }

    [Test]
    public async Task MoveSelectedToFolder_UpdatesFolderId()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.SelectedNode = workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().Single(node => node.Id == id);
        await WaitForEditor(workspace, id);

        await workspace.MoveSelectedToFolderCommand.ExecuteAsync(folderId);

        Assert.That(host.TypingTexts.Items[id].FolderId, Is.EqualTo(folderId));
        Assert.That(
            workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().Single(node => node.Id == id).FolderId,
            Is.EqualTo(folderId));
    }

    [Test]
    public async Task FailedSave_KeepsSelectionOnTheOpenDraft()
    {
        using var host = new EditorTestHost();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(firstId, "Кот", "Кот сидит на окне."));
        host.TypingTexts.Seed(Details(secondId, "Дом", "Дом стоит у реки."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.SelectedNode = workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().Single(node => node.Id == firstId);
        await WaitForEditor(workspace, firstId);

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = new string('а', TypingLimits.MaxBodyLength + 1);
        workspace.SelectedNode = workspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().Single(node => node.Id == secondId);
        await WaitForSelection(workspace, firstId);

        Assert.That(workspace.SelectedRightPane, Is.SameAs(editor));
        Assert.That(editor.Body, Has.Length.EqualTo(TypingLimits.MaxBodyLength + 1));
        Assert.That(host.TypingTexts.Items[firstId].Body, Is.EqualTo("Кот сидит на окне."));
        Assert.That(((TypingCustomTextNodeViewModel)workspace.SelectedNode).Id, Is.EqualTo(firstId));
    }

    private static TypingTextDetails Details(
        Guid id,
        string title,
        string body,
        TypingLanguage language = TypingLanguage.Ru,
        Guid? folderId = null) =>
        new(id, title, language, body, "AAAAAA", folderId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

    private static async Task WaitForEditor(TypingWorkspaceViewModel workspace, Guid id)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (workspace.SelectedRightPane is TypingTextEditorViewModel editor && editor.Id == id)
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail("Редактор текста не открылся.");
    }

    private static async Task WaitForSelection(TypingWorkspaceViewModel workspace, Guid id)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (workspace.SelectedNode is TypingCustomTextNodeViewModel node && node.Id == id)
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail("Выделение не вернулось к открытому тексту.");
    }
}
