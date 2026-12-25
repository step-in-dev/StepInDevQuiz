using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TypingWorkspaceFolderTests
{
    [Test]
    public async Task NewFolder_WhileBuiltInOpen_SelectsFolderWithoutReselectingBuiltIn()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectBuiltInNodeAsync(workspace.FindBuiltInNode("ru-warmup-01")!);
        workspace.PromptTextAsync = (_, _, _, _) => Task.FromResult<string?>("6А");

        await workspace.NewFolderCommand.ExecuteAsync(null);

        var folder = Folder(workspace, "6А");
        Assert.That(workspace.SelectedNode, Is.SameAs(folder));
        Assert.That(workspace.SelectedBuiltInNode, Is.Null);
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).IsBuiltIn, Is.True);
    }

    [Test]
    public async Task FolderClick_FlushesCatalogSettings()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;
        catalog.EnableEn = false;
        Assert.That(host.TypingCatalog.UpdateCallCount, Is.EqualTo(0));

        await workspace.SelectNodeAsync(workspace.FindFolderNode(folderId));
        Assert.That(host.TypingCatalog.UpdateCallCount, Is.EqualTo(1));

        Assert.That(workspace.SelectedNode, Is.SameAs(workspace.FindFolderNode(folderId)));
        Assert.That(workspace.SelectedRightPane, Is.SameAs(catalog));
        Assert.That(host.TypingCatalog.Settings.EnableEn, Is.False);
    }

    [Test]
    public async Task DuplicateBuiltIn_CreatesAndOpensCustomCopy()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectBuiltInNodeAsync(workspace.FindBuiltInNode("be-warmup-01")!);

        await workspace.DuplicateBuiltInCommand.ExecuteAsync(null);

        var copy = host.TypingTexts.Items.Values.Single();
        Assert.That(copy.Language, Is.EqualTo(TypingLanguage.Be));
        Assert.That(workspace.FindCustomNode(copy.Id), Is.Not.Null);
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Id, Is.EqualTo(copy.Id));
    }

    [Test]
    public async Task DuplicateBuiltIn_WhenCopyFails_ShowsError()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectBuiltInNodeAsync(workspace.FindBuiltInNode("be-warmup-01")!);
        host.TypingTexts.FailNextDuplicateBuiltIn = true;

        await workspace.DuplicateBuiltInCommand.ExecuteAsync(null);

        Assert.That(host.TypingTexts.Items, Is.Empty);
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Не удалось дублировать текст."]));
    }

    [Test]
    public async Task DuplicateBuiltIn_UsesSelectedBuiltInNodeWhileDirtyCustomEditorSaves()
    {
        using var host = new EditorTestHost();
        var customId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(customId, "Кот", "Кот сидит на окне.", TypingLanguage.Ru));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(customId));
        var belarusian = workspace.FindBuiltInNode("be-warmup-01")!;

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.TypingTexts.BeforeUpdateAsync = async _ =>
        {
            entered.TrySetResult();
            await release.Task;
        };

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = "Кот сидит на окне снова.";
        var selecting = workspace.SelectBuiltInNodeAsync(belarusian);
        await entered.Task;
        Assert.That(workspace.ActiveTarget, Is.EqualTo(LibraryTarget.BuiltInItem("be-warmup-01")));
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Id, Is.EqualTo(customId));

        var duplicating = workspace.DuplicateBuiltInCommand.ExecuteAsync(null);
        release.TrySetResult();
        await selecting;
        await duplicating;

        var copy = host.TypingTexts.Items.Values.Single(item => item.Id != customId);
        Assert.That(copy.Language, Is.EqualTo(TypingLanguage.Be));
        Assert.That(workspace.FindCustomNode(copy.Id), Is.Not.Null);
    }

    [Test]
    public async Task NewFolder_IsSelectedAndAcceptsNewText()
    {
        using var host = new EditorTestHost();
        var existingId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(existingId, "Cat", "The cat sits here.", TypingLanguage.En));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(existingId));
        workspace.PromptTextAsync = (_, _, _, _) => Task.FromResult<string?>("6А");

        await workspace.NewFolderCommand.ExecuteAsync(null);

        var folder = Folder(workspace, "6А");
        Assert.That(folder.ItemCount, Is.EqualTo(0));
        Assert.That(workspace.SelectedNode, Is.SameAs(folder));

        await workspace.NewTextCommand.ExecuteAsync(null);

        var created = host.TypingTexts.Items.Values.Single(item => item.Id != existingId);
        Assert.That(created.Language, Is.EqualTo(TypingLanguage.Ru));
        Assert.That(created.FolderId, Is.EqualTo(folder.Id));
        Assert.That(Folder(workspace, "6А").ItemCount, Is.EqualTo(1));
        Assert.That(workspace.FindCustomNode(created.Id), Is.Not.Null);
    }

    [Test]
    public async Task ImportTxt_PutsImportedTextInTheSelectedFolder()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.PromptTextAsync = (_, _, _, _) => Task.FromResult<string?>("6А");
        await workspace.NewFolderCommand.ExecuteAsync(null);
        var folder = Folder(workspace, "6А");
        var path = Path.Combine(Path.GetTempPath(), $"typing-import-{Guid.NewGuid():N}-cat.txt");
        await File.WriteAllTextAsync(path, "The cat sits here.");
        workspace.PickOpenTxtPathAsync = () => Task.FromResult<string?>(path);

        try
        {
            await workspace.ImportTxtCommand.ExecuteAsync(null);
        }
        finally
        {
            File.Delete(path);
        }

        var created = host.TypingTexts.Items.Values.Single();
        Assert.That(created.Language, Is.EqualTo(TypingLanguage.Ru));
        Assert.That(created.FolderId, Is.EqualTo(folder.Id));
        Assert.That(created.Title, Is.EqualTo(Path.GetFileNameWithoutExtension(path)));
        Assert.That(created.Body, Is.EqualTo("The cat sits here."));
        Assert.That(Folder(workspace, "6А").ItemCount, Is.EqualTo(1));
    }

    [Test]
    public async Task Search_HidesNonMatchingFoldersAndClearRestoresThem()
    {
        using var host = new EditorTestHost();
        var schoolId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(schoolId, "Школа", DateTimeOffset.UtcNow));
        host.TypingFolders.Seed(new TypingFolderSummary(Guid.NewGuid(), "Пустая", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Кот", "Кот сидит на окне.", folderId: schoolId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        workspace.SearchText = "house";

        Assert.That(workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Select(node => node.Name), Is.Empty);

        workspace.ClearSearchCommand.Execute(null);

        Assert.That(Folder(workspace, "Школа").ItemCount, Is.EqualTo(1));
        Assert.That(Folder(workspace, "Пустая").ItemCount, Is.EqualTo(0));
    }

    [Test]
    public async Task NewFolder_WhileSearching_ClearsSearchWhenHiddenAndSelectsNewFolder()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.SearchText = "house";
        workspace.PromptTextAsync = (_, _, _, _) => Task.FromResult<string?>("6А");

        await workspace.NewFolderCommand.ExecuteAsync(null);

        Assert.That(workspace.SearchText, Is.Empty);
        var folder = Folder(workspace, "6А");
        Assert.That(workspace.SelectedNode, Is.SameAs(folder));
    }

    [Test]
    public async Task RenameFolder_WhileItemOpen_KeepsFolderSelected()
    {
        using var host = new EditorTestHost();
        var schoolId = Guid.NewGuid();
        var textId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(schoolId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details(textId, "Кот", "Кот сидит на окне.", folderId: schoolId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(textId));
        await workspace.SelectNodeAsync(workspace.FindFolderNode(schoolId));
        workspace.PromptTextAsync = (_, _, _, _) => Task.FromResult<string?>("Лицей");

        await workspace.RenameFolderCommand.ExecuteAsync(null);

        var folder = Folder(workspace, "Лицей");
        Assert.That(workspace.SelectedNode, Is.SameAs(folder));
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Id, Is.EqualTo(textId));
    }

    [Test]
    public async Task DeleteFolder_WhileSearchHidesSiblingTexts_UsesStandardConfirmAndDeletesAllTexts()
    {
        using var host = new EditorTestHost();
        var schoolId = Guid.NewGuid();
        var catId = Guid.NewGuid();
        var houseId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(schoolId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details(catId, "Кот", "Кот сидит на окне.", folderId: schoolId));
        host.TypingTexts.Seed(Details(houseId, "Дом", "Дом стоит у реки.", folderId: schoolId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.SearchText = "Кот";
        await workspace.SelectNodeAsync(workspace.FindFolderNode(schoolId));
        Assert.That(Folder(workspace, "Школа").ItemCount, Is.EqualTo(1));

        string? confirmMessage = null;
        workspace.ConfirmAsync = (_, message) =>
        {
            confirmMessage = message;
            return Task.FromResult(true);
        };

        await workspace.DeleteSelectedCommand.ExecuteAsync(null);

        Assert.That(confirmMessage, Is.EqualTo("Удалить папку «Школа» и все тексты в ней?"));
        Assert.That(workspace.FindFolderNode(schoolId), Is.Null);
        Assert.That(host.TypingTexts.Items.ContainsKey(catId), Is.False);
        Assert.That(host.TypingTexts.Items.ContainsKey(houseId), Is.False);
    }

    [Test]
    public async Task BodyOverLimit_DeleteFolderContainingOpenDraft_DoesNotRequireSave()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var textId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details(textId, "Черновик", "Кот сидит на окне.", folderId: folderId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.OpenCustomAsync(textId);
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = new string('а', TypingLimits.MaxBodyLength + 1);
        var folder = workspace.FindFolderNode(folderId)!;
        await workspace.SelectNodeAsync(folder);
        workspace.ConfirmAsync = (_, _) => Task.FromResult(true);

        Assert.That(workspace.SelectedNode, Is.SameAs(workspace.FindFolderNode(folderId)));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Текст не должен превышать 4000 символов."]));

        await workspace.DeleteSelectedCommand.ExecuteAsync(null);

        Assert.That(workspace.FindFolderNode(folderId), Is.Null);
        Assert.That(host.TypingTexts.Items.ContainsKey(textId), Is.False);
        Assert.That(workspace.SelectedRightPane, Is.Null);
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Idle));
        Assert.That(host.Shell.SaveError, Is.Empty);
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
        await workspace.SelectNodeAsync(workspace.FindFolderNode(schoolId));
        workspace.PromptTextAsync = (_, _, _, _) => Task.FromResult<string?>("Лицей");

        await workspace.RenameFolderCommand.ExecuteAsync(null);

        Assert.That(workspace.SearchText, Is.Empty);
        var folder = Folder(workspace, "Лицей");
        Assert.That(workspace.SelectedNode, Is.SameAs(folder));
    }

    private static LibraryFolderNodeViewModel Folder(TypingWorkspaceViewModel workspace, string name) =>
        workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single(node => node.Name == name);

    private static TypingTextDetails Details(
        Guid id,
        string title,
        string body,
        TypingLanguage language = TypingLanguage.Ru,
        Guid? folderId = null) =>
        new(id, title, language, body, "AAAAAA", folderId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
}
