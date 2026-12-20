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

    [Test]
    public async Task SelectBuiltIn_SelectsImmediatelyWhileSaveIsPending()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: id));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(id));

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.TypingTexts.BeforeUpdateAsync = async _ =>
        {
            entered.TrySetResult();
            await release.Task;
        };

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = "Кот сидит на окне снова.";
        var builtIn = workspace.FindBuiltInNode("ru-warmup-01")!;
        var selecting = workspace.SelectBuiltInNodeAsync(builtIn);
        await entered.Task;

        Assert.That(workspace.SelectedBuiltInNode, Is.SameAs(builtIn));
        Assert.That(workspace.IsBuiltInItemSelected, Is.True);
        Assert.That(workspace.SelectedNode, Is.Null);
        Assert.That(workspace.SelectedRightPane, Is.SameAs(editor));

        release.TrySetResult();
        await selecting;
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var opened = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        Assert.That(opened.IsBuiltIn, Is.True);
        Assert.That(opened.BuiltInId, Is.EqualTo("ru-warmup-01"));
    }

    [Test]
    public async Task FailedSave_KeepsCustomSelectionWhenOpeningBuiltIn()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: id));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(id));

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = new string('а', TypingLimits.MaxBodyLength + 1);
        await workspace.SelectBuiltInNodeAsync(workspace.FindBuiltInNode("ru-warmup-01")!);

        Assert.That(workspace.SelectedRightPane, Is.SameAs(editor));
        Assert.That(workspace.SelectedBuiltInNode, Is.Null);
        Assert.That(((TypingTextNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(id));
    }

    [Test]
    public async Task FailedOpen_FromBuiltIn_RestoresBuiltInSelection()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: id));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectBuiltInNodeAsync(workspace.FindBuiltInNode("ru-warmup-01")!);
        host.TypingTexts.FailNextGetById = true;

        await workspace.SelectNodeAsync(workspace.FindCustomNode(id));

        Assert.That(workspace.SelectedBuiltInNode, Is.SameAs(workspace.FindBuiltInNode("ru-warmup-01")));
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).IsBuiltIn, Is.True);
        Assert.That(workspace.SelectedNode, Is.Null);
    }

    [Test]
    public async Task FailedOpen_FromCatalog_ClearsCustomSelection()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: id));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        host.TypingTexts.FailNextGetById = true;

        await workspace.SelectNodeAsync(workspace.FindCustomNode(id));

        Assert.That(workspace.SelectedNode, Is.Null);
        Assert.That(workspace.IsCatalogSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingCatalogSettingsViewModel>());
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Текст не найден."]));
    }

    [Test]
    public async Task RegenerateCode_UpdatesTreeSearchCodeAndUpdatedAt()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        var updatedAt = Now.AddDays(-2);
        host.TypingTexts.Seed(Details("Кот", updatedAt, id: id));
        var workspace = host.Shell.TypingWorkspace;
        workspace.NowProvider = () => Now;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(id));
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        var previousCode = editor.Code;
        editor.ConfirmAsync = (_, _) => Task.FromResult(true);
        workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        await editor.RegenerateCodeCommand.ExecuteAsync(null);

        var node = workspace.FindCustomNode(id)!;
        Assert.That(editor.Code, Is.Not.EqualTo(previousCode));
        Assert.That(node.SearchCode, Is.EqualTo(editor.Code));
        Assert.That(node.UpdatedAt, Is.EqualTo(Now));
        Assert.That(TitlesIn(workspace, LibraryDateBucket.Today), Does.Contain("Кот"));
    }

    [Test]
    public async Task OpenCustomAsync_ReportsGetByIdFailure()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: id));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        host.TypingTexts.FailNextGetById = true;

        await workspace.OpenCustomAsync(id);

        Assert.That(workspace.SelectedRightPane, Is.Null);
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Текст не найден."]));
    }

    [Test]
    public async Task OpenCustomAsync_IgnoresStaleLoadWhenSelectionMovesAway()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", Now));
        host.TypingTexts.Seed(Details("Кот", Now, id: firstId));
        host.TypingTexts.Seed(Details("Дом", Now, id: secondId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.OpenCustomAsync(firstId);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.TypingTexts.BeforeGetByIdAsync = async (id, _) =>
        {
            if (id != secondId)
            {
                return;
            }

            entered.TrySetResult();
            await release.Task;
        };

        var opening = workspace.OpenCustomAsync(secondId);
        await entered.Task;
        await workspace.SelectNodeAsync(workspace.FindFolderNode(folderId));
        release.TrySetResult();
        await opening;

        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Id, Is.EqualTo(firstId));
    }

    [Test]
    public async Task SyncEditorRow_DoesNotStampUpdatedAtBeforeSave()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        var updatedAt = Now.AddDays(-2);
        host.TypingTexts.Seed(Details("Кот", updatedAt, id: id));
        var workspace = host.Shell.TypingWorkspace;
        workspace.NowProvider = () => Now;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(id));

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = "Кот сидит на окне снова.";
        workspace.SyncEditorRow(editor);

        Assert.That(workspace.FindCustomNode(id)!.UpdatedAt, Is.EqualTo(updatedAt));
    }

    [Test]
    public async Task DirtyCustomSwitch_InDateGroupedSort_OpensClickedText()
    {
        using var host = new EditorTestHost();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: firstId));
        host.TypingTexts.Seed(Details("Дом", Now, id: secondId));
        var workspace = host.Shell.TypingWorkspace;
        workspace.NowProvider = () => Now;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(firstId));
        workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = "Кот сидит на окне снова.";
        await workspace.SelectNodeAsync(workspace.FindCustomNode(secondId));

        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Id, Is.EqualTo(secondId));
        Assert.That(((TypingTextNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(secondId));
        Assert.That(workspace.SelectedBuiltInNode, Is.Null);
        Assert.That(host.TypingTexts.Items[firstId].Body, Is.EqualTo("Кот сидит на окне снова."));
    }

    [Test]
    public async Task DirtyCustomSwitch_ToBuiltIn_InDateGroupedSort_SelectsOnlyBuiltIn()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: id));
        var workspace = host.Shell.TypingWorkspace;
        workspace.NowProvider = () => Now;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(id));
        workspace.SetSortOrderCommand.Execute(LibrarySortOrder.UpdatedNewest);

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = "Кот сидит на окне снова.";
        var builtIn = workspace.FindBuiltInNode("ru-warmup-01")!;
        await workspace.SelectBuiltInNodeAsync(builtIn);

        Assert.That(workspace.SelectedNode, Is.Null);
        Assert.That(workspace.SelectedBuiltInNode, Is.SameAs(builtIn));
        var opened = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        Assert.That(opened.IsBuiltIn, Is.True);
        Assert.That(opened.BuiltInId, Is.EqualTo("ru-warmup-01"));
        Assert.That(host.TypingTexts.Items[id].Body, Is.EqualTo("Кот сидит на окне снова."));
    }

    [Test]
    public async Task DirtyCustomSwitch_WhileSearching_OpensClickedText()
    {
        using var host = new EditorTestHost();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот у окна", Now, id: firstId));
        host.TypingTexts.Seed(Details("Кот на крыше", Now, id: secondId));
        var workspace = host.Shell.TypingWorkspace;
        workspace.NowProvider = () => Now;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(firstId));
        workspace.SearchText = "Кот";

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = "Кот сидит на окне снова.";
        await workspace.SelectNodeAsync(workspace.FindCustomNode(secondId));

        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Id, Is.EqualTo(secondId));
        Assert.That(((TypingTextNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(secondId));
        Assert.That(host.TypingTexts.Items[firstId].Body, Is.EqualTo("Кот сидит на окне снова."));
    }

    [Test]
    public async Task FailedSave_DoesNotRollBackANewerClick()
    {
        using var host = new EditorTestHost();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: firstId));
        host.TypingTexts.Seed(Details("Дом", Now, id: secondId));
        host.TypingTexts.Seed(Details("Сад", Now, id: thirdId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(firstId));

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var updates = 0;
        host.TypingTexts.BeforeUpdateAsync = async _ =>
        {
            if (Interlocked.Increment(ref updates) != 1)
            {
                return;
            }

            entered.TrySetResult();
            await release.Task;
        };
        host.TypingTexts.FailNextUpdateCount = 1;

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = "Кот сидит на окне снова.";
        var openingSecond = workspace.SelectNodeAsync(workspace.FindCustomNode(secondId));
        await entered.Task;
        var openingThird = workspace.SelectNodeAsync(workspace.FindCustomNode(thirdId));
        release.TrySetResult();
        await openingSecond;
        await openingThird;

        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Id, Is.EqualTo(thirdId));
        Assert.That(((TypingTextNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(thirdId));
    }

    [Test]
    public async Task FailedCatalogLoad_RestoresOpenedItemSelection()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: id));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(id));
        host.TypingCatalog.FailNextGetSettings = true;

        await workspace.SelectCatalogCommand.ExecuteAsync(null);

        Assert.That(((TypingTextNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(id));
        Assert.That(workspace.IsCatalogSelected, Is.False);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Id, Is.EqualTo(id));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Не удалось загрузить каталог."]));
    }

    [Test]
    public async Task FailedCatalogSave_KeepsCatalogPaneWhenOpeningCustom()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: id));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;
        host.TypingCatalog.FailUpdates = true;
        catalog.EnableEn = false;

        await workspace.SelectNodeAsync(workspace.FindCustomNode(id));

        Assert.That(workspace.SelectedRightPane, Is.SameAs(catalog));
        Assert.That(workspace.IsCatalogSelected, Is.True);
        Assert.That(workspace.SelectedNode, Is.Null);
        Assert.That(catalog.EnableEn, Is.False);
        Assert.That(host.Notifier.Errors, Is.Not.Empty);
        Assert.That(host.Notifier.Errors, Has.All.EqualTo("Не удалось сохранить каталог."));
    }

    [Test]
    public async Task NewText_DoesNotOverrideANewerClickDuringRebuild()
    {
        using var host = new EditorTestHost();
        var openId = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: openId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(openId));

        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        host.TypingFolders.ListEntered = entered;
        host.TypingFolders.HoldList = release;

        var creating = workspace.NewTextCommand.ExecuteAsync(null);
        await entered.Task;
        var createdId = host.TypingTexts.Items.Keys.Single(id => id != openId);
        await workspace.SelectNodeAsync(workspace.FindCustomNode(openId));
        release.TrySetResult(true);
        await creating;

        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Id, Is.EqualTo(openId));
        Assert.That(((TypingTextNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(openId));
        Assert.That(workspace.FindCustomNode(createdId), Is.Not.Null);
    }

    [Test]
    public async Task MoveItemByDrag_DoesNotOverrideANewerClickDuringRebuild()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var draggedId = Guid.NewGuid();
        var openId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", Now));
        host.TypingTexts.Seed(Details("Кот", Now, folderId, draggedId));
        host.TypingTexts.Seed(Details("Дом", Now, id: openId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(openId));

        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        host.TypingFolders.ListEntered = entered;
        host.TypingFolders.HoldList = release;

        var moving = workspace.MoveItemByDragAsync(draggedId, null);
        await entered.Task;
        await workspace.SelectNodeAsync(workspace.FindCustomNode(openId));
        release.TrySetResult(true);
        await moving;

        Assert.That(host.TypingTexts.Items[draggedId].FolderId, Is.Null);
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Id, Is.EqualTo(openId));
        Assert.That(((TypingTextNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(openId));
    }

    [Test]
    public async Task MissingBuiltInNode_RestoresOpenedItemSelection()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details("Кот", Now, id: id));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(id));
        var missing = new TypingBuiltInItemNodeViewModel(
            new BuiltInTypingText(
                "missing-built-in",
                "AAAAAA",
                "Нет такого",
                TypingLanguage.Ru,
                TypingCategory.Warmup,
                "Нет такого текста."));

        await workspace.SelectBuiltInNodeAsync(missing);

        Assert.That(((TypingTextNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(id));
        Assert.That(workspace.SelectedBuiltInNode, Is.Null);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Id, Is.EqualTo(id));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Встроенный текст не найден."]));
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
