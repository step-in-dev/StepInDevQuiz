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
        Assert.That(workspace.FindCustomNode(id), Is.Not.Null);
        Assert.That(CustomTexts(workspace).Count(), Is.EqualTo(1));
        Assert.That(BuiltInTexts(workspace).Count(), Is.EqualTo(60));
        Assert.That(workspace.CustomItemCount, Is.EqualTo(1));
        Assert.That(workspace.BuiltInItemCount, Is.EqualTo(60));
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

        Assert.That(CustomTexts(workspace), Is.Empty);
        Assert.That(BuiltInTexts(workspace).All(node => node.Language == TypingLanguage.Be), Is.True);
        Assert.That(workspace.BuiltInItemCount, Is.EqualTo(20));
    }

    [Test]
    public async Task LanguageFilter_HidesRedundantLanguageBadgesAndGroupHeaders()
    {
        using var host = new EditorTestHost();
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Кот", "Кот сидит на окне.", TypingLanguage.Ru));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        Assert.That(CustomTexts(workspace).All(node => node.HasBadge), Is.True);
        Assert.That(BuiltInTexts(workspace).All(node => !node.HasBadge), Is.True);
        Assert.That(
            LanguageGroups(workspace).Select(node => (node.Title, node.LeafCount)),
            Is.EqualTo(new[] { ("Русский", 20), ("English", 20), ("Беларуская", 20) }));

        workspace.FilterRuCommand.Execute(null);

        Assert.That(CustomTexts(workspace).All(node => !node.HasBadge), Is.True);
        Assert.That(BuiltInTexts(workspace).All(node => !node.HasBadge), Is.True);
        Assert.That(LanguageGroups(workspace), Is.Empty);
        Assert.That(
            workspace.BuiltInRoots.OfType<LibraryBuiltInGroupNodeViewModel>().Select(node => node.Title),
            Does.Contain("Разминка"));

        workspace.FilterAllCommand.Execute(null);

        Assert.That(CustomTexts(workspace).All(node => node.HasBadge), Is.True);
        Assert.That(BuiltInTexts(workspace).All(node => !node.HasBadge), Is.True);
        Assert.That(LanguageGroups(workspace).Any(node => node.Title == "Русский"), Is.True);
    }

    [Test]
    public async Task BuiltInTree_UsesSmartDefaultExpansion()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        var russian = LanguageGroups(workspace).Single(node => node.Title == "Русский");
        var english = LanguageGroups(workspace).Single(node => node.Title == "English");
        var belarusian = LanguageGroups(workspace).Single(node => node.Title == "Беларуская");
        Assert.That(russian.IsExpanded, Is.True);
        Assert.That(english.IsExpanded, Is.False);
        Assert.That(belarusian.IsExpanded, Is.False);
        Assert.That(Category(russian, "Разминка").IsExpanded, Is.True);
        Assert.That(Category(russian, "Тексты").IsExpanded, Is.False);
        Assert.That(Category(russian, "Информатика").IsExpanded, Is.False);
        Assert.That(Category(russian, "Сложные").IsExpanded, Is.False);

        workspace.FilterEnCommand.Execute(null);

        var categories = workspace.BuiltInRoots.OfType<LibraryBuiltInGroupNodeViewModel>().ToList();
        Assert.That(categories.All(node => !node.IsPrimaryGroup), Is.True);
        Assert.That(categories.Single(node => node.Title == "Разминка").IsExpanded, Is.True);
        Assert.That(categories.Where(node => node.Title != "Разминка").All(node => !node.IsExpanded), Is.True);
    }

    [Test]
    public async Task Search_AutoExpandsMatchesAndRestoresFoldState()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        var russian = LanguageGroups(workspace).Single(node => node.Title == "Русский");
        russian.IsExpanded = false;
        var english = LanguageGroups(workspace).Single(node => node.Title == "English");
        Assert.That(english.IsExpanded, Is.False);

        workspace.SearchText = "seashells";

        english = LanguageGroups(workspace).Single(node => node.Title == "English");
        Assert.That(english.IsExpanded, Is.True);
        Assert.That(Category(english, "Сложные").IsExpanded, Is.True);
        Assert.That(BuiltInTexts(workspace).Any(node => node.Title == "She sells seashells"), Is.True);
        Assert.That(workspace.ShowCustomSection, Is.False);
        Assert.That(workspace.ShowBuiltInSection, Is.True);

        workspace.ClearSearchCommand.Execute(null);

        russian = LanguageGroups(workspace).Single(node => node.Title == "Русский");
        english = LanguageGroups(workspace).Single(node => node.Title == "English");
        Assert.That(russian.IsExpanded, Is.False);
        Assert.That(english.IsExpanded, Is.False);
        Assert.That(workspace.ShowCustomSection, Is.True);
    }

    [Test]
    public async Task ClearSearch_KeepsTheOpenNestedBuiltInRowVisible()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        workspace.SearchText = "Дом і двор";
        await workspace.SelectBuiltInNodeAsync(workspace.FindBuiltInNode("be-warmup-01")!);
        await WaitForBuiltInEditor(workspace, "be-warmup-01");

        workspace.ClearSearchCommand.Execute(null);

        var belarusian = LanguageGroups(workspace).Single(node => node.Title == "Беларуская");
        Assert.That(belarusian.IsExpanded, Is.True);
        Assert.That(Category(belarusian, "Разминка").IsExpanded, Is.True);
        Assert.That(workspace.SelectedBuiltInNode, Is.SameAs(workspace.FindBuiltInNode("be-warmup-01")));
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).Title, Is.EqualTo("Дом і двор"));
    }

    [Test]
    public async Task EmptyStates_ReflectCustomLibraryAndSearch()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        Assert.That(workspace.ShowCustomEmptyState, Is.True);
        Assert.That(workspace.HasNoSearchResults, Is.False);
        Assert.That(workspace.ShowCustomSection, Is.True);

        workspace.SearchText = "нет-такого-текста-xyz";

        Assert.That(workspace.HasNoSearchResults, Is.True);
        Assert.That(workspace.ShowCustomEmptyState, Is.False);
        Assert.That(workspace.ShowCustomSection, Is.False);
        Assert.That(workspace.ShowBuiltInSection, Is.False);

        workspace.ClearSearchCommand.Execute(null);

        Assert.That(workspace.HasNoSearchResults, Is.False);
        Assert.That(workspace.ShowCustomEmptyState, Is.True);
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
        Assert.That(CustomTexts(workspace).Select(node => node.Id), Is.EqualTo(new[] { id }));

        workspace.ClearSearchCommand.Execute(null);

        Assert.That(workspace.SearchText, Is.Empty);
        Assert.That(workspace.HasSearchText, Is.False);
        Assert.That(CustomTexts(workspace).Count(), Is.EqualTo(2));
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

        var folder = workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single(node => node.Name == "Школа");
        Assert.That(folder.IsExpanded, Is.True);
        Assert.That(folder.Items.OfType<TypingTextNodeViewModel>().Any(node => node.Id == textId), Is.True);
        Assert.That(workspace.FindCustomNode(textId), Is.Not.Null);
    }

    [Test]
    public async Task Autosave_KeepsTheSelectedCustomRow()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.SelectedNode = workspace.FindCustomNode(id);
        await WaitForEditor(workspace, id);

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Title = "Кот на окне";
        await editor.SaveQuietAsync();

        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingTextNodeViewModel>());
        Assert.That(((TypingTextNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(id));
        Assert.That(workspace.IsSingleItemSelected, Is.True);
    }

    [Test]
    public async Task AutosaveTitle_UpdatesCustomNodeInPlaceWithoutResettingBuiltInOrCustomCollections()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.FilterRuCommand.Execute(null);
        workspace.SelectedNode = workspace.FindCustomNode(id);
        await WaitForEditor(workspace, id);

        var customChanged = false;
        var builtInChanged = false;
        workspace.TreeRoots.CollectionChanged += (_, _) => customChanged = true;
        workspace.BuiltInRoots.CollectionChanged += (_, _) => builtInChanged = true;
        var node = workspace.FindCustomNode(id)!;

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Title = "Кот на окне";
        await editor.SaveQuietAsync();

        Assert.That(customChanged, Is.False);
        Assert.That(builtInChanged, Is.False);
        Assert.That(workspace.FindCustomNode(id), Is.SameAs(node));
        Assert.That(node.DisplayTitle, Is.EqualTo("Кот на окне"));
    }

    [Test]
    public async Task AutosaveLanguageChange_RebuildsCustomTreeWithoutTouchingBuiltInTree()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.FilterRuCommand.Execute(null);
        workspace.SelectedNode = workspace.FindCustomNode(id);
        await WaitForEditor(workspace, id);

        var builtInChanged = false;
        workspace.BuiltInRoots.CollectionChanged += (_, _) => builtInChanged = true;

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Language = TypingLanguage.En;
        await editor.SaveQuietAsync();

        Assert.That(workspace.FindCustomNode(id), Is.Null);
        Assert.That(workspace.CustomItemCount, Is.EqualTo(0));
        Assert.That(builtInChanged, Is.False);
        Assert.That(workspace.BuiltInItemCount, Is.EqualTo(20));
    }

    [Test]
    public async Task NestedFolderAutosave_UpdatesTheSelectedRow()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Конспект", "Кот сидит на окне.", folderId: folderId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.SelectedNode = workspace.FindCustomNode(id);
        await WaitForEditor(workspace, id);

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Title = "Конспект урока";
        editor.Body = "Коротко";
        workspace.SyncEditorRow(editor);
        await editor.SaveQuietAsync();

        var node = workspace.FindCustomNode(id);
        Assert.That(workspace.SelectedNode, Is.SameAs(node));
        Assert.That(node!.DisplayTitle, Is.EqualTo("Конспект урока"));
        Assert.That(node.ShowNotReadyIndicator, Is.True);
        Assert.That(node.ToolTipText, Does.Contain("Не готов к прохождению"));
        Assert.That(node.ToolTipText, Does.Contain("Изменён:"));
        Assert.That(node.ToolTipText, Does.Contain("Создан:"));
        var folder = workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single();
        Assert.That(folder.IsExpanded, Is.True);
    }

    [Test]
    public async Task Autosave_KeepsACollapsedFolderClosed()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Конспект", "Кот сидит на окне.", folderId: folderId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        workspace.SelectedNode = workspace.FindCustomNode(id);
        await WaitForEditor(workspace, id);

        var folder = workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single();
        folder.IsExpanded = false;
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Title = "Конспект урока";
        await editor.SaveQuietAsync();

        folder = workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single();
        Assert.That(folder.IsExpanded, Is.False);
        Assert.That(workspace.FindCustomNode(id)!.DisplayTitle, Is.EqualTo("Конспект урока"));
        Assert.That(workspace.SelectedNode, Is.SameAs(workspace.FindCustomNode(id)));
    }

    [Test]
    public async Task FoldState_SurvivesLanguageFilterAndCollapsedParents()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        var english = LanguageGroups(workspace).Single(node => node.Title == "English");
        english.IsExpanded = true;
        Category(english, "Тексты").IsExpanded = true;
        english.IsExpanded = false;

        workspace.FilterEnCommand.Execute(null);

        var filtered = workspace.BuiltInRoots.OfType<LibraryBuiltInGroupNodeViewModel>().ToList();
        Assert.That(filtered.Single(node => node.Title == "Разминка").IsExpanded, Is.True);
        Assert.That(filtered.Single(node => node.Title == "Тексты").IsExpanded, Is.False);

        workspace.FilterAllCommand.Execute(null);

        english = LanguageGroups(workspace).Single(node => node.Title == "English");
        Assert.That(english.IsExpanded, Is.False);
        Assert.That(Category(english, "Тексты").IsExpanded, Is.True);
        Assert.That(Category(english, "Разминка").IsExpanded, Is.False);
    }

    [Test]
    public async Task CustomTexts_ShowNotReadyIndicatorOnlyWhenIncomplete()
    {
        using var host = new EditorTestHost();
        var readyId = Guid.NewGuid();
        var draftId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(readyId, "Кот", "Кот сидит на окне."));
        host.TypingTexts.Seed(Details(draftId, "Черновик", "Коротко"));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        Assert.That(workspace.FindCustomNode(readyId)!.ShowNotReadyIndicator, Is.False);
        Assert.That(workspace.FindCustomNode(draftId)!.ShowNotReadyIndicator, Is.True);
        Assert.That(workspace.FindCustomNode(draftId)!.ToolTipText, Does.Contain("Не готов к прохождению"));
        Assert.That(workspace.FindCustomNode(readyId)!.ToolTipText, Does.Not.Contain("Не готов к прохождению"));
        Assert.That(workspace.FindCustomNode(draftId)!.ToolTipText, Does.Contain("Создан:"));
        Assert.That(workspace.FindCustomNode(readyId)!.ToolTipText, Does.Contain("Создан:"));
    }

    [Test]
    public async Task TextToolTips_ShowTitleStatsAndDatesWithoutCodeLanguageOrCategory()
    {
        using var host = new EditorTestHost();
        var created = new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
        var updated = new DateTimeOffset(2026, 12, 20, 14, 30, 0, TimeSpan.Zero);
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(new TypingTextDetails(
            id,
            "Кот",
            TypingLanguage.Ru,
            "Кот сидит на окне.",
            "AAAAAA",
            FolderId: null,
            created,
            updated));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();

        var customStats = TypingTextNormalizer.ComputeStats("Кот сидит на окне.");
        Assert.That(
            workspace.FindCustomNode(id)!.ToolTipText.Split('\n'),
            Is.EqualTo(new[]
            {
                "Кот",
                TypingUiCopy.FormatTextStats(customStats.CharCount, customStats.WordCount),
                "Изменён: " + LibraryItemFormatting.FormatFullDateTime(updated),
                "Создан: " + LibraryItemFormatting.FormatFullDateTime(created)
            }));

        var builtIn = BuiltInTexts(workspace).Single(node => node.Title == "Home and yard");
        var builtInStats = TypingTextNormalizer.ComputeStats(builtIn.Body);
        Assert.That(
            builtIn.ToolTipText.Split('\n'),
            Is.EqualTo(new[]
            {
                "Home and yard",
                TypingUiCopy.FormatTextStats(builtInStats.CharCount, builtInStats.WordCount)
            }));
        AssertOmitsLibraryMeta(workspace.FindCustomNode(id)!.ToolTipText);
        AssertOmitsLibraryMeta(builtIn.ToolTipText);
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
        workspace.SelectedNode = workspace.FindCustomNode(id);
        await WaitForEditor(workspace, id);

        await workspace.MoveItemByDragAsync(id, folderId);

        Assert.That(host.TypingTexts.Items[id].FolderId, Is.EqualTo(folderId));
        Assert.That(workspace.FindCustomNode(id)!.FolderId, Is.EqualTo(folderId));
        var folder = workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single(node => node.Id == folderId);
        Assert.That(folder.Items.OfType<TypingTextNodeViewModel>().Any(node => node.Id == id), Is.True);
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
        workspace.SelectedNode = workspace.FindCustomNode(firstId);
        await WaitForEditor(workspace, firstId);

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = new string('а', TypingLimits.MaxBodyLength + 1);
        workspace.SelectedNode = workspace.FindCustomNode(secondId);
        await WaitForSelection(workspace, firstId);

        Assert.That(workspace.SelectedRightPane, Is.SameAs(editor));
        Assert.That(editor.Body, Has.Length.EqualTo(TypingLimits.MaxBodyLength + 1));
        Assert.That(host.TypingTexts.Items[firstId].Body, Is.EqualTo("Кот сидит на окне."));
        Assert.That(((TypingTextNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(firstId));
    }

    private static void AssertOmitsLibraryMeta(string tip)
    {
        Assert.That(tip, Does.Not.Contain("Код:"));
        Assert.That(tip, Does.Not.Contain("Папка:"));
        Assert.That(tip, Does.Not.Contain("RU"));
        Assert.That(tip, Does.Not.Contain("EN"));
        Assert.That(tip, Does.Not.Contain("BE"));
        Assert.That(tip, Does.Not.Contain("Разминка"));
        Assert.That(tip, Does.Not.Contain("Тексты"));
    }


    private static IEnumerable<ViewModelBase> EnumerateLibrary(IEnumerable<ViewModelBase> roots)
    {
        foreach (var node in roots)
        {
            yield return node;
            if (node is LibraryBuiltInGroupNodeViewModel group)
            {
                foreach (var child in EnumerateLibrary(group.Items))
                {
                    yield return child;
                }
            }
            else if (node is ILibraryGroupNode folder)
            {
                foreach (var child in folder.Items)
                {
                    yield return child;
                }
            }
        }
    }

    private static IEnumerable<TypingTextNodeViewModel> CustomTexts(TypingWorkspaceViewModel workspace) =>
        EnumerateLibrary(workspace.TreeRoots).OfType<TypingTextNodeViewModel>();

    private static IEnumerable<TypingBuiltInItemNodeViewModel> BuiltInTexts(TypingWorkspaceViewModel workspace) =>
        EnumerateLibrary(workspace.BuiltInRoots).OfType<TypingBuiltInItemNodeViewModel>();

    private static IEnumerable<LibraryBuiltInGroupNodeViewModel> LanguageGroups(
        TypingWorkspaceViewModel workspace) =>
        workspace.BuiltInRoots.OfType<LibraryBuiltInGroupNodeViewModel>().Where(node => node.IsPrimaryGroup);

    private static LibraryBuiltInGroupNodeViewModel Category(
        LibraryBuiltInGroupNodeViewModel language,
        string title) =>
        language.Items.OfType<LibraryBuiltInGroupNodeViewModel>().Single(node => node.Title == title);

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

    private static async Task WaitForBuiltInEditor(TypingWorkspaceViewModel workspace, string id)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (workspace.SelectedRightPane is TypingTextEditorViewModel editor
                && editor.IsBuiltIn
                && editor.BuiltInId == id)
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail("Редактор встроенного текста не открылся.");
    }

    private static async Task WaitForSelection(TypingWorkspaceViewModel workspace, Guid id)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (workspace.SelectedNode is TypingTextNodeViewModel node && node.Id == id)
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail("Выделение не вернулось к открытому тексту.");
    }
}
