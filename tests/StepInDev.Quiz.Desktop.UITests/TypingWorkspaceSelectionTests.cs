using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class TypingWorkspaceSelectionTests
{
    [AvaloniaTest]
    public async Task ClickingAcrossCustomAndBuiltInLists_KeepsTheSelectedRow()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Кот",
            TypingLanguage.Ru,
            "Кот сидит на окне.",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        host.TypingTexts.Seed(details);
        await host.Shell.TypingWorkspace.LoadAsync();

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;

        ClickRow(window, "Кот");
        await WaitForEditor(workspace, builtIn: false);
        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingTextNodeViewModel>());
        Assert.That(workspace.IsSingleItemSelected, Is.True);

        ClickRow(window, "а, о, в, л — исходная позиция");
        await WaitForEditor(workspace, builtIn: true);
        Assert.That(workspace.SelectedBuiltInNode, Is.InstanceOf<TypingBuiltInItemNodeViewModel>());
        Assert.That(workspace.IsBuiltInItemSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var builtInEditor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        Assert.That(builtInEditor.IsBuiltIn, Is.True);

        ClickRow(window, "Кот");
        await WaitForEditor(workspace, builtIn: false);
        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingTextNodeViewModel>());
        Assert.That(workspace.IsSingleItemSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var customEditor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        Assert.That(customEditor.IsBuiltIn, Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-cross-list-selection"));
    }

    [AvaloniaTest]
    public async Task CatalogTileAndTreeSelection_StayMutuallyExclusive()
    {
        using var host = new EditorTestHost();
        host.TypingTexts.Seed(new TypingTextDetails(
            Guid.NewGuid(),
            "Кот",
            TypingLanguage.Ru,
            "Кот сидит на окне.",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow));
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;

        ClickRow(window, "Кот");
        await WaitForEditor(workspace, builtIn: false);
        ClickCatalogTile(window);
        await WaitForCatalog(workspace);
        Dispatcher.UIThread.RunJobs();

        Assert.That(workspace.IsCatalogSelected, Is.True);
        Assert.That(workspace.SelectedNode, Is.Null);
        Assert.That(workspace.SelectedBuiltInNode, Is.Null);
        Assert.That(CustomTree(window).SelectedItem, Is.Null);
        Assert.That(BuiltInTree(window).SelectedItem, Is.Null);
        Assert.That(CatalogTile(window).Classes.Contains("active"), Is.True);

        ClickRow(window, "Кот");
        await WaitForEditor(workspace, builtIn: false);
        Dispatcher.UIThread.RunJobs();

        Assert.That(workspace.IsCatalogSelected, Is.False);
        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingTextNodeViewModel>());
        Assert.That(CatalogTile(window).Classes.Contains("active"), Is.False);
        Assert.That(CustomTree(window).SelectedItem, Is.SameAs(workspace.SelectedNode));
    }

    [AvaloniaTest]
    public async Task CatalogCard_SitsAboveLibraryTreeAsStudentEntry()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;
        var tile = CatalogTile(window);
        var tree = window.GetVisualDescendants().OfType<LibraryTreeView>().Single();

        Assert.That(tile.GetVisualAncestors().OfType<LibraryTreeView>(), Is.Empty);
        Assert.That(ToolTip.GetTip(tile), Is.Null);
        var tileBottom = tile.TranslatePoint(new Point(0, tile.Bounds.Height), window)
            ?? throw new AssertionException("Карточка каталога должна быть на окне.");
        var treeTop = tree.TranslatePoint(new Point(0, 0), window)
            ?? throw new AssertionException("Дерево текстов должно быть на окне.");
        Assert.That(treeTop.Y - tileBottom.Y, Is.EqualTo(12).Within(0.5));
        var chevron = tile.GetVisualDescendants().OfType<PathIcon>().Single(icon => icon.Name == "CatalogChevron");
        var indicator = tile.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "CatalogActiveIndicator");
        Assert.That(chevron.IsVisible, Is.True);
        Assert.That(BrushColor(chevron.Foreground), Is.EqualTo(Color.Parse("#5B6B7A")));
        Assert.That(BrushColor(indicator.Background), Is.EqualTo(Colors.Transparent));

        Assert.That(tree.CardHeader.IsVisible, Is.True);
        Assert.That(tree.CardHeader.Text, Is.EqualTo("Отдельные тексты"));
        var headerBottom = tree.CardHeader.TranslatePoint(new Point(0, tree.CardHeader.Bounds.Height), window)
            ?? throw new AssertionException("Заголовок списка текстов должен быть на окне.");
        var searchTop = tree.SearchChrome.TranslatePoint(new Point(0, 0), window)
            ?? throw new AssertionException("Строка поиска должна быть на окне.");
        Assert.That(headerBottom.Y, Is.LessThanOrEqualTo(searchTop.Y));

        var labels = tile.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToArray();
        Assert.That(labels, Does.Contain("Каталог для учеников"));
        Assert.That(labels, Does.Contain("Ученики выбирают текст сами"));
        Assert.That(labels, Does.Not.Contain("Код"));
        Assert.That(labels, Does.Not.Contain(host.TypingCatalog.Settings.Code));

        ClickCatalogTile(window);
        await WaitForCatalog(workspace);
        Dispatcher.UIThread.RunJobs();
        Assert.That(BrushColor(indicator.Background), Is.EqualTo(Color.Parse("#2C7A7B")));
        Assert.That(BrushColor(chevron.Foreground), Is.EqualTo(Color.Parse("#2C7A7B")));
        Assert.That(
            window.GetVisualDescendants().OfType<TextBlock>().Any(block =>
                block.Text == "Каталог для учеников"
                && block.FindAncestorOfType<TypingCatalogSettingsView>() is not null),
            Is.True);
    }

    [AvaloniaTest]
    public async Task ClickingALibraryHeader_KeepsTheOpenTextSelected()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;

        ClickRow(window, "а, о, в, л — исходная позиция");
        await WaitForEditor(workspace, builtIn: true);
        Assert.That(workspace.IsBuiltInItemSelected, Is.True);

        ClickSection(window, "ВСТРОЕННЫЕ");
        Dispatcher.UIThread.RunJobs();
        Assert.That(workspace.IsBuiltInSectionExpanded, Is.False);
        AssertOpenBuiltIn(workspace, window);

        ClickSection(window, "ВСТРОЕННЫЕ");
        Dispatcher.UIThread.RunJobs();
        Assert.That(workspace.IsBuiltInSectionExpanded, Is.True);
        AssertOpenBuiltIn(workspace, window);

        ClickRow(window, "Русский");
        Dispatcher.UIThread.RunJobs();
        AssertOpenBuiltIn(workspace, window);

        ClickRow(window, "Тексты");
        Dispatcher.UIThread.RunJobs();
        window.MouseMove(new Point(8, 8));
        Dispatcher.UIThread.RunJobs();
        AssertOpenBuiltIn(workspace, window);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-header-click-keeps-selection"));
    }

    [AvaloniaTest]
    public async Task DoubleClickingAGroup_TogglesExpanded()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(new TypingTextDetails(
            Guid.NewGuid(),
            "Конспект",
            TypingLanguage.Ru,
            "Кот сидит на окне.",
            "AAAAAA",
            folderId,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow));
        await host.Shell.TypingWorkspace.LoadAsync();

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var folder = host.Shell.TypingWorkspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single();
        Assert.That(folder.IsExpanded, Is.True);

        DoubleClickRow(window, "Школа");
        Assert.That(folder.IsExpanded, Is.False);

        var touchTyping = host.Shell.TypingWorkspace.BuiltInRoots
            .OfType<LibraryBuiltInGroupNodeViewModel>()
            .Single(node => node.Title == "Русский")
            .Items.OfType<LibraryBuiltInGroupNodeViewModel>()
            .Single(node => node.Title == "Десять пальцев");
        Assert.That(touchTyping.IsExpanded, Is.True);
        DoubleClickRow(window, "Десять пальцев");
        Assert.That(touchTyping.IsExpanded, Is.False);
    }

    [AvaloniaTest]
    public async Task EscapeInSearchBox_ClearsSearch()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var search = window.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name == "SearchBox");
        host.Shell.TypingWorkspace.SearchText = "Дом";
        Dispatcher.UIThread.RunJobs();
        search.Focus();
        Dispatcher.UIThread.RunJobs();

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Shell.TypingWorkspace.SearchText, Is.Empty);
        Assert.That(host.Shell.TypingWorkspace.HasSearchText, Is.False);
    }

    [AvaloniaTest]
    public async Task UnmatchedSearch_ShowsEmptyStateAndClearRestoresTree()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        host.Shell.TypingWorkspace.SearchText = "нет-такого-текста-xyz";
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Shell.TypingWorkspace.HasNoSearchResults, Is.True);
        var empty = window.GetVisualDescendants().OfType<StackPanel>().Single(panel => panel.Name == "EmptySearchState");
        Assert.That(empty.IsVisible, Is.True);
        Assert.That(
            empty.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == "Ничего не найдено"),
            Is.True);

        var clear = empty.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Сбросить поиск");
        var center = clear.TranslatePoint(
            new Point(Math.Max(clear.Bounds.Width / 2, 8), Math.Max(clear.Bounds.Height / 2, 8)),
            window) ?? throw new AssertionException("Кнопка сброса поиска должна быть на окне.");
        window.MouseMove(center);
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Shell.TypingWorkspace.SearchText, Is.Empty);
        Assert.That(host.Shell.TypingWorkspace.HasNoSearchResults, Is.False);
        Assert.That(
            window.GetVisualDescendants().OfType<TreeView>().Any(tree => tree.Name == "BuiltInTree"),
            Is.True);
    }

    [AvaloniaTest]
    public async Task SelectingNestedBuiltInText_KeepsCustomHeaderVisible()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        await host.Shell.TypingWorkspace.SelectBuiltInNodeAsync(host.Shell.TypingWorkspace.FindBuiltInNode("be-warmup-01")!);
        await WaitForEditor(host.Shell.TypingWorkspace, builtIn: true);
        Dispatcher.UIThread.RunJobs();

        Assert.That(
            window.GetVisualDescendants().OfType<TextBlock>().Any(block =>
                block.Text == "МОИ ТЕКСТЫ" && block.IsVisible),
            Is.True);
        Assert.That(
            window.GetVisualDescendants().OfType<Button>().Any(button =>
                ToolTip.GetTip(button) as string == "Новый текст" && button.IsVisible),
            Is.True);
        Assert.That(
            window.GetVisualDescendants().OfType<TextBlock>().Any(block =>
                block.Text == "Пока нет своих текстов" && block.IsVisible),
            Is.True);
        Assert.That(
            window.GetVisualDescendants().OfType<TextBlock>().Any(block =>
                block.Text == "Школьны перапынак" && IsOnScreen(window, block)),
            Is.True);
    }

    [AvaloniaTest]
    public async Task ClearSearch_KeepsTheOpenNestedBuiltInRowOnScreen()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;

        workspace.SearchText = "Школьны перапынак";
        Dispatcher.UIThread.RunJobs();
        await workspace.SelectBuiltInNodeAsync(workspace.FindBuiltInNode("be-warmup-01")!);
        await WaitForEditor(workspace, builtIn: true);
        Dispatcher.UIThread.RunJobs();

        workspace.ClearSearchCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.That(workspace.SelectedBuiltInNode, Is.InstanceOf<TypingBuiltInItemNodeViewModel>());
        Assert.That(workspace.SelectedBuiltInNode!.Id, Is.EqualTo("be-warmup-01"));
        var belarusian = workspace.BuiltInRoots
            .OfType<LibraryBuiltInGroupNodeViewModel>()
            .Single(node => node.Title == "Беларуская");
        Assert.That(belarusian.IsExpanded, Is.True);
        Assert.That(
            window.GetVisualDescendants().OfType<TextBlock>().Any(block =>
                block.Text == "Школьны перапынак" && IsOnScreen(window, block)),
            Is.True);
        Assert.That(
            window.GetVisualDescendants().OfType<TextBlock>().Any(block =>
                block.Text == "МОИ ТЕКСТЫ" && block.IsVisible),
            Is.True);
    }

    [AvaloniaTest]
    public async Task LanguageGroupColors_UsePlannedBrushes()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        var russian = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(block => block.Text == "Русский");
        var warmup = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(block => block.Text == "Разминка");
        Assert.That(BrushColor(russian.Foreground), Is.EqualTo(Color.Parse("#1D2A3A")));
        Assert.That(BrushColor(warmup.Foreground), Is.EqualTo(Color.Parse("#3D4F5F")));
    }

    [AvaloniaTest]
    public async Task NewFolder_HighlightsFolderAndAllowsAddingText()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;
        workspace.PromptTextAsync = (_, _, _, _) => Task.FromResult<string?>("6А");
        Dispatcher.UIThread.RunJobs();

        await workspace.NewFolderCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        var customTree = window.GetVisualDescendants().OfType<TreeView>().Single(tree => tree.Name == "LibraryTree");
        var folder = workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single(node => node.Name == "6А");
        Assert.That(customTree.IsVisible, Is.True);
        Assert.That(customTree.SelectedItem, Is.SameAs(folder));
        Assert.That(
            window.GetVisualDescendants().OfType<TextBlock>().Any(block =>
                block.Text == "6А" && IsOnScreen(window, block)),
            Is.True);

        await workspace.NewTextCommand.ExecuteAsync(null);
        await WaitForEditor(workspace, builtIn: false);
        Dispatcher.UIThread.RunJobs();

        var created = host.TypingTexts.Items.Values.Single();
        Assert.That(created.Language, Is.EqualTo(TypingLanguage.Ru));
        Assert.That(created.FolderId, Is.EqualTo(folder.Id));
        Assert.That(workspace.FindFolderNode(folder.Id)!.ItemCount, Is.EqualTo(1));
    }

    [AvaloniaTest]
    public async Task RightClick_SelectsTheRowBeforeTheContextMenu()
    {
        using var host = new EditorTestHost();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        host.TypingTexts.Seed(new TypingTextDetails(
            firstId, "Кот", TypingLanguage.Ru, "Кот сидит на окне.", "AAAAAA", null,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(new TypingTextDetails(
            secondId, "Дом", TypingLanguage.Ru, "Дом стоит у реки.", "BBBBBB", null,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;

        ClickRow(window, "Кот");
        await WaitForEditor(workspace, builtIn: false);

        var row = FindRow(window, "Дом");
        var click = CenterOnWindow(window, row);
        window.MouseMove(click);
        window.MouseDown(click, MouseButton.Right);
        window.MouseUp(click, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();

        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingTextNodeViewModel>());
        Assert.That(((TypingTextNodeViewModel)workspace.SelectedNode!).Id, Is.EqualTo(secondId));
    }

    private static bool IsOnScreen(Window window, Visual visual)
    {
        if (!visual.IsVisible || visual.Bounds.Width <= 0 || visual.Bounds.Height <= 0)
        {
            return false;
        }

        var origin = visual.TranslatePoint(new Point(0, 0), window);
        if (origin is not { } point
            || point.Y + visual.Bounds.Height <= 0
            || point.Y >= window.Bounds.Height)
        {
            return false;
        }

        foreach (var scroller in visual.GetVisualAncestors().OfType<ScrollViewer>())
        {
            var local = visual.TranslatePoint(new Point(0, 0), scroller);
            if (local is not { } inScroller)
            {
                return false;
            }

            var item = new Rect(inScroller, visual.Bounds.Size);
            var viewport = new Rect(scroller.Viewport);
            if (!item.Intersects(viewport))
            {
                return false;
            }
        }

        return true;
    }

    private static Color BrushColor(IBrush? brush) =>
        brush is ISolidColorBrush solid
            ? solid.Color
            : throw new AssertionException("Ожидалась сплошная кисть.");

    private static void AssertOpenBuiltIn(TypingWorkspaceViewModel workspace, Window window)
    {
        Assert.That(workspace.SelectedBuiltInNode, Is.InstanceOf<TypingBuiltInItemNodeViewModel>());
        Assert.That(workspace.IsBuiltInItemSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        Assert.That(editor.IsBuiltIn, Is.True);
        Assert.That(editor.Title, Is.EqualTo("а, о, в, л — исходная позиция"));
        var builtInTree = window.GetVisualDescendants().OfType<TreeView>().Single(tree => tree.Name == "BuiltInTree");
        if (!workspace.IsBuiltInSectionExpanded)
        {
            return;
        }

        Assert.That(builtInTree.SelectedItem, Is.SameAs(workspace.SelectedBuiltInNode));
        Assert.That(
            builtInTree.GetVisualDescendants().OfType<TreeViewItem>().Any(item =>
                item.IsSelected
                && item.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == "а, о, в, л — исходная позиция")),
            Is.True);
    }

    private static void ClickRow(Window window, string title) => ClickVisual(window, FindRow(window, title));

    private static void ClickCatalogTile(Window window) => ClickVisual(window, CatalogTile(window));

    private static Button CatalogTile(Window window) =>
        window.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("typing-catalog-tile"));

    private static TreeView CustomTree(Window window) =>
        window.GetVisualDescendants().OfType<TreeView>().Single(tree => tree.Name == "LibraryTree");

    private static TreeView BuiltInTree(Window window) =>
        window.GetVisualDescendants().OfType<TreeView>().Single(tree => tree.Name == "BuiltInTree");

    private static void DoubleClickRow(Window window, string title)
    {
        var row = FindRow(window, title);
        var clickInWindow = CenterOnWindow(window, row);
        window.MouseMove(clickInWindow);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void ClickSection(Window window, string title)
    {
        var toggle = window.GetVisualDescendants()
            .OfType<ToggleButton>()
            .First(button => button.Classes.Contains("library-section-toggle")
                && button.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == title));
        ClickVisual(window, toggle);
    }

    private static Border FindRow(Window window, string title)
    {
        var item = window.GetVisualDescendants()
            .OfType<TreeViewItem>()
            .First(node => node.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == title)
                && node.GetVisualDescendants().OfType<TreeViewItem>()
                    .All(child => !child.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == title)));
        return item.GetVisualDescendants().OfType<Border>().First(border => border.Name == "PART_LayoutRoot");
    }

    private static void ClickVisual(Window window, Visual visual)
    {
        var clickInWindow = CenterOnWindow(window, visual);
        window.MouseMove(clickInWindow);
        window.MouseDown(clickInWindow, MouseButton.Left);
        window.MouseUp(clickInWindow, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static Point CenterOnWindow(Window window, Visual visual)
    {
        var center = new Point(Math.Max(visual.Bounds.Width / 2, 8), Math.Max(visual.Bounds.Height / 2, 8));
        return visual.TranslatePoint(center, window)
            ?? throw new AssertionException("Строка списка должна быть на окне.");
    }

    private static async Task WaitForEditor(TypingWorkspaceViewModel workspace, bool builtIn)
    {
        for (var i = 0; i < 40; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (workspace.SelectedRightPane is TypingTextEditorViewModel editor && editor.IsBuiltIn == builtIn)
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("Редактор текста не открылся.");
    }

    private static async Task WaitForCatalog(TypingWorkspaceViewModel workspace)
    {
        for (var i = 0; i < 40; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (workspace.SelectedRightPane is TypingCatalogSettingsViewModel)
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("Панель каталога для учеников не открылась.");
    }
}
