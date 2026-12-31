using Avalonia;
using Avalonia.Controls;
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
public sealed class TypingWorkspaceLibraryTreeTests
{
    [AvaloniaTest]
    public async Task CustomAndBuiltInContextMenus_OmitRemovedActions()
    {
        using var host = new EditorTestHost();
        host.TypingTexts.Seed(Details("Кот"));
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var treeView = window.GetVisualDescendants().OfType<LibraryTreeView>().Single();
        var workspace = host.Shell.TypingWorkspace;

        ClickRow(window, "Кот");
        await WaitForEditor(workspace, builtIn: false);
        var customHeaders = MenuHeaders(treeView.LibraryTree.ContextMenu);
        Assert.That(customHeaders, Does.Contain("Экспорт в .txt…"));
        Assert.That(customHeaders, Does.Contain("Удалить…"));
        Assert.That(customHeaders, Does.Not.Contain("Дублировать"));
        Assert.That(customHeaders, Does.Not.Contain("Переместить в корень"));
        Assert.That(customHeaders, Does.Not.Contain("Переместить в папку"));

        ClickRow(window, "а о в л");
        await WaitForEditor(workspace, builtIn: true);
        var builtInHeaders = MenuHeaders(treeView.BuiltInTree.ContextMenu);
        Assert.That(builtInHeaders, Is.EqualTo(["Дублировать в мои тексты"]));
        Assert.That(builtInHeaders, Does.Not.Contain("Копировать код"));
    }

    [AvaloniaTest]
    public async Task BuiltInContextMenu_SuppressedOnGroupHeaderEvenWhenItemSelected()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var treeView = window.GetVisualDescendants().OfType<LibraryTreeView>().Single();
        var workspace = host.Shell.TypingWorkspace;

        ClickRow(window, "а о в л");
        await WaitForEditor(workspace, builtIn: true);
        Assert.That(treeView.BuiltInTree.SelectedItem, Is.InstanceOf<LibraryBuiltInItemNodeViewModel>());

        Assert.That(ContextMenuOpens(window, treeView, FindRow(window, "Русский")), Is.False);
        Assert.That(ContextMenuOpens(window, treeView, FindRow(window, "а о в л")), Is.True);
    }

    [AvaloniaTest]
    public async Task Drag_MovesCustomTextIntoFolder_AndRejectsBuiltInTree()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var textId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details("Кот", textId));
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var treeView = window.GetVisualDescendants().OfType<LibraryTreeView>().Single();
        var workspace = host.Shell.TypingWorkspace;
        var item = workspace.FindCustomNode(textId)!;

        treeView.BeginActiveDrag(item);
        Dispatcher.UIThread.RunJobs();
        var transfer = Transfer(treeView, textId);
        var builtInPoint = CenterOnWindow(window, FindRow(window, "а о в л"));
        window.DragDrop(builtInPoint, Avalonia.Input.Raw.RawDragEventType.DragEnter, transfer, DragDropEffects.Move);
        window.DragDrop(builtInPoint, Avalonia.Input.Raw.RawDragEventType.DragOver, transfer, DragDropEffects.Move);
        Dispatcher.UIThread.RunJobs();
        Assert.That(DragSubtitle(treeView), Is.EqualTo("Нельзя переместить во встроенные"));
        window.DragDrop(builtInPoint, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Move);
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.TypingTexts.Items[textId].FolderId, Is.Null);

        treeView.BeginActiveDrag(item);
        var folderPoint = CenterOnWindow(window, FindRow(window, "Школа"));
        window.DragDrop(folderPoint, Avalonia.Input.Raw.RawDragEventType.DragEnter, transfer, DragDropEffects.Move);
        window.DragDrop(folderPoint, Avalonia.Input.Raw.RawDragEventType.DragOver, transfer, DragDropEffects.Move);
        Dispatcher.UIThread.RunJobs();
        Assert.That(DragSubtitle(treeView), Is.EqualTo("Переместить в «Школа»"));
        window.DragDrop(folderPoint, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Move);
        await WaitForFolder(host, textId, folderId);
        Assert.That(workspace.FindFolderNode(folderId)!.ItemCount, Is.EqualTo(1));
    }

    [AvaloniaTest]
    public async Task Drag_RootDropZone_WorksWhenBuiltInSectionOverflows()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var textId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details("Кот", textId, folderId));
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 480);
        var treeView = window.GetVisualDescendants().OfType<LibraryTreeView>().Single();
        var workspace = host.Shell.TypingWorkspace;
        ExpandBuiltInGroups(workspace);
        Dispatcher.UIThread.RunJobs();
        var item = workspace.FindCustomNode(textId)!;

        treeView.BeginActiveDrag(item);
        Dispatcher.UIThread.RunJobs();
        var transfer = Transfer(treeView, textId);
        var rootPoint = CenterOnWindow(window, treeView.RootDropZone);
        window.DragDrop(rootPoint, Avalonia.Input.Raw.RawDragEventType.DragEnter, transfer, DragDropEffects.Move);
        window.DragDrop(rootPoint, Avalonia.Input.Raw.RawDragEventType.DragOver, transfer, DragDropEffects.Move);
        Dispatcher.UIThread.RunJobs();
        Assert.That(DragSubtitle(treeView), Is.EqualTo("Переместить в корень"));
        window.DragDrop(rootPoint, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Move);
        await WaitForFolder(host, textId, folderId: null);
        Assert.That(host.TypingTexts.Items[textId].FolderId, Is.Null);
    }

    [AvaloniaTest]
    public async Task Drag_RejectsDropOnBuiltInHeaderDividerAndCollapsedSection()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var nestedId = Guid.NewGuid();
        var rootId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details("Кот", nestedId, folderId));
        host.TypingTexts.Seed(Details("Дом", rootId));
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var treeView = window.GetVisualDescendants().OfType<LibraryTreeView>().Single();
        var workspace = host.Shell.TypingWorkspace;
        var item = workspace.FindCustomNode(nestedId)!;

        AssertRejectedBuiltInDrop(window, treeView, item, nestedId, FindLabel(window, "ВСТРОЕННЫЕ"));
        Assert.That(host.TypingTexts.Items[nestedId].FolderId, Is.EqualTo(folderId));

        treeView.BeginActiveDrag(item);
        Dispatcher.UIThread.RunJobs();
        Hover(window, CenterOnWindow(window, FindRow(window, "Школа")), Transfer(treeView, nestedId));
        var builtInMid = treeView.BuiltInSection.TranslatePoint(
            new Point(0, treeView.BuiltInSection.Bounds.Height / 2),
            treeView.TreeScroll)
            ?? throw new AssertionException("Секция встроенных должна быть на окне.");
        var paddingPoint = treeView.TreeScroll.TranslatePoint(new Point(-2, builtInMid.Y), window)
            ?? throw new AssertionException("Список библиотеки должен быть на окне.");
        AssertRejectedNonDrop(window, treeView, nestedId, paddingPoint, folderId, host);
        Assert.That(host.TypingTexts.Items[nestedId].FolderId, Is.EqualTo(folderId));

        var transfer = Transfer(treeView, nestedId);
        treeView.BeginActiveDrag(item);
        Dispatcher.UIThread.RunJobs();
        var rootPoint = CenterOnWindow(window, FindRow(window, "Дом"));
        Hover(window, rootPoint, transfer);
        Assert.That(DragSubtitle(treeView), Is.EqualTo("Переместить в корень"));
        AssertRejectedBuiltInDrop(window, treeView, item, nestedId, FindLabel(window, "ВСТРОЕННЫЕ"), beginDrag: false);
        Assert.That(host.TypingTexts.Items[nestedId].FolderId, Is.EqualTo(folderId));

        AssertRejectedNonDropAfterTreeHover(
            window, treeView, item, nestedId, ExactCenterOnWindow(window, treeView.SectionDivider), folderId, host);
        Assert.That(host.TypingTexts.Items[nestedId].FolderId, Is.EqualTo(folderId));

        workspace.IsBuiltInSectionExpanded = false;
        Dispatcher.UIThread.RunJobs();
        AssertRejectedBuiltInDrop(window, treeView, item, nestedId, FindLabel(window, "ВСТРОЕННЫЕ"));
        Assert.That(host.TypingTexts.Items[nestedId].FolderId, Is.EqualTo(folderId));
        Assert.That(workspace.FindCustomNode(nestedId)!.FolderId, Is.EqualTo(folderId));

        AssertRejectedNonDropAfterTreeHover(
            window, treeView, item, nestedId, CenterOnWindow(window, treeView.CardHeader), folderId, host);
        Assert.That(host.TypingTexts.Items[nestedId].FolderId, Is.EqualTo(folderId));

        AssertRejectedNonDropAfterTreeHover(
            window, treeView, item, nestedId, CenterOnWindow(window, treeView.SearchChrome), folderId, host);
        Assert.That(host.TypingTexts.Items[nestedId].FolderId, Is.EqualTo(folderId));

        AssertRejectedNonDropAfterTreeHover(
            window, treeView, item, nestedId, CenterOnWindow(window, treeView.CustomSectionHeader), folderId, host);
        Assert.That(host.TypingTexts.Items[nestedId].FolderId, Is.EqualTo(folderId));

        treeView.BeginActiveDrag(item);
        Dispatcher.UIThread.RunJobs();
        var folderPoint = CenterOnWindow(window, FindRow(window, "Школа"));
        Hover(window, folderPoint, transfer);
        Assert.That(DragSubtitle(treeView), Is.EqualTo("Уже в этой папке"));
        var belowBuiltIn = treeView.BuiltInSection.TranslatePoint(
            new Point(treeView.BuiltInSection.Bounds.Width / 2, treeView.BuiltInSection.Bounds.Height + 24),
            window) ?? throw new AssertionException("Секция встроенных должна быть на окне.");
        Hover(window, belowBuiltIn, transfer);
        Assert.That(treeView.DragTooltipOverlay.IsTooltipVisible, Is.False);
        window.DragDrop(belowBuiltIn, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Move);
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.TypingTexts.Items[nestedId].FolderId, Is.EqualTo(folderId));

        treeView.BeginActiveDrag(item);
        Dispatcher.UIThread.RunJobs();
        Hover(window, folderPoint, transfer);
        Assert.That(DragSubtitle(treeView), Is.EqualTo("Уже в этой папке"));
        var rootDropPoint = CenterOnWindow(window, treeView.RootDropZone);
        Hover(window, rootDropPoint, transfer);
        Assert.That(DragSubtitle(treeView), Is.EqualTo("Переместить в корень"));
        window.DragDrop(rootDropPoint, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Move);
        await WaitForFolder(host, nestedId, folderId: null);
        Assert.That(host.TypingTexts.Items[nestedId].FolderId, Is.Null);
    }

    private static DataTransfer Transfer(LibraryTreeView treeView, Guid id)
    {
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.Create(treeView.ItemIdFormat, id.ToString("N")));
        return transfer;
    }

    private static string? DragSubtitle(LibraryTreeView treeView) =>
        treeView.GetVisualDescendants()
            .OfType<TextBlock>()
            .FirstOrDefault(block => block.Name == "SubtitleBlock")
            ?.Text;

    private static void Hover(Window window, Point point, DataTransfer transfer)
    {
        window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.DragOver, transfer, DragDropEffects.Move);
        Dispatcher.UIThread.RunJobs();
    }

    private static void AssertRejectedNonDrop(
        Window window,
        LibraryTreeView treeView,
        Guid textId,
        Point point,
        Guid folderId,
        EditorTestHost host)
    {
        var transfer = Transfer(treeView, textId);
        Hover(window, point, transfer);
        Assert.That(treeView.DragTooltipOverlay.IsTooltipVisible, Is.False);
        window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Move);
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.TypingTexts.Items[textId].FolderId, Is.EqualTo(folderId));
    }

    private static void AssertRejectedNonDropAfterTreeHover(
        Window window,
        LibraryTreeView treeView,
        LibraryItemNodeViewModel item,
        Guid textId,
        Point point,
        Guid folderId,
        EditorTestHost host)
    {
        treeView.BeginActiveDrag(item);
        Dispatcher.UIThread.RunJobs();
        Hover(window, CenterOnWindow(window, FindRow(window, "Школа")), Transfer(treeView, textId));
        Assert.That(treeView.DragTooltipOverlay.IsTooltipVisible, Is.True);
        AssertRejectedNonDrop(window, treeView, textId, point, folderId, host);
    }

    private static List<string> MenuHeaders(ContextMenu? menu) =>
        menu?.Items.OfType<MenuItem>().Select(item => item.Header?.ToString() ?? string.Empty).ToList()
        ?? [];

    private static bool ContextMenuOpens(Window window, LibraryTreeView treeView, Visual target)
    {
        treeView.BuiltInTree.ContextMenu?.Close();
        Dispatcher.UIThread.RunJobs();
        var point = CenterOnWindow(window, target);
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Right);
        window.MouseUp(point, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        var opened = treeView.BuiltInTree.ContextMenu?.IsOpen == true;
        treeView.BuiltInTree.ContextMenu?.Close();
        Dispatcher.UIThread.RunJobs();
        return opened;
    }

    private static void AssertRejectedBuiltInDrop(
        Window window,
        LibraryTreeView treeView,
        LibraryItemNodeViewModel item,
        Guid textId,
        Visual target,
        bool beginDrag = true,
        bool centerExactly = false)
    {
        var transfer = Transfer(treeView, textId);
        if (beginDrag)
        {
            treeView.BeginActiveDrag(item);
            Dispatcher.UIThread.RunJobs();
        }

        var point = centerExactly ? ExactCenterOnWindow(window, target) : CenterOnWindow(window, target);
        Hover(window, point, transfer);
        Assert.That(treeView.DragTooltipOverlay.IsTooltipVisible, Is.True);
        Assert.That(DragSubtitle(treeView), Is.EqualTo("Нельзя переместить во встроенные"));
        window.DragDrop(point, Avalonia.Input.Raw.RawDragEventType.Drop, transfer, DragDropEffects.Move);
        Dispatcher.UIThread.RunJobs();
    }

    private static void ExpandBuiltInGroups(TypingWorkspaceViewModel workspace)
    {
        foreach (var language in workspace.BuiltInRoots.OfType<LibraryBuiltInGroupNodeViewModel>())
        {
            language.IsExpanded = true;
            foreach (var category in language.Items.OfType<LibraryBuiltInGroupNodeViewModel>())
            {
                category.IsExpanded = true;
            }
        }
    }

    private static TextBlock FindLabel(Window window, string text) =>
        window.GetVisualDescendants()
            .OfType<TextBlock>()
            .First(block => block.Text == text && block.IsVisible);

    private static TypingTextDetails Details(string title, Guid? id = null, Guid? folderId = null) =>
        new(id ?? Guid.NewGuid(), title, TypingLanguage.Ru, "Кот сидит на окне.", "AAAAAA", folderId,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

    private static void ClickRow(Window window, string title)
    {
        var click = CenterOnWindow(window, FindRow(window, title));
        window.MouseMove(click);
        window.MouseDown(click, MouseButton.Left);
        window.MouseUp(click, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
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

    private static Point CenterOnWindow(Window window, Visual visual)
    {
        var center = new Point(Math.Max(visual.Bounds.Width / 2, 8), Math.Max(visual.Bounds.Height / 2, 8));
        return visual.TranslatePoint(center, window)
            ?? throw new AssertionException("Строка списка должна быть на окне.");
    }

    private static Point ExactCenterOnWindow(Window window, Visual visual)
    {
        var center = new Point(visual.Bounds.Width / 2, visual.Bounds.Height / 2);
        return visual.TranslatePoint(center, window)
            ?? throw new AssertionException("Разделитель секций должен быть на окне.");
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

    private static async Task WaitForFolder(EditorTestHost host, Guid textId, Guid? folderId)
    {
        for (var i = 0; i < 40; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (host.TypingTexts.Items[textId].FolderId == folderId)
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("Текст не переместился в папку.");
    }
}
