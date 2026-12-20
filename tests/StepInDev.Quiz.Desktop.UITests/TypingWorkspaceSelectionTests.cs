using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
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
        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingCustomTextNodeViewModel>());
        Assert.That(workspace.IsCustomTextSelected, Is.True);

        ClickRow(window, "Дом и двор");
        await WaitForEditor(workspace, builtIn: true);
        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingBuiltInTextNodeViewModel>());
        Assert.That(workspace.IsBuiltInTextSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var builtInEditor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        Assert.That(builtInEditor.IsBuiltIn, Is.True);

        ClickRow(window, "Кот");
        await WaitForEditor(workspace, builtIn: false);
        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingCustomTextNodeViewModel>());
        Assert.That(workspace.IsCustomTextSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var customEditor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        Assert.That(customEditor.IsBuiltIn, Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-cross-list-selection"));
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

        ClickRow(window, "Дом и двор");
        await WaitForEditor(workspace, builtIn: true);
        Assert.That(workspace.IsBuiltInTextSelected, Is.True);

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
        var folder = host.Shell.TypingWorkspace.CustomNodes.OfType<TypingFolderNodeViewModel>().Single();
        Assert.That(folder.IsExpanded, Is.True);

        DoubleClickRow(window, "Школа");
        Assert.That(folder.IsExpanded, Is.False);

        var warmup = host.Shell.TypingWorkspace.BuiltInNodes
            .OfType<TypingBuiltInGroupNodeViewModel>()
            .Single(node => node.Title == "Русский")
            .Items.OfType<TypingBuiltInGroupNodeViewModel>()
            .Single(node => node.Title == "Разминка");
        Assert.That(warmup.IsExpanded, Is.True);
        DoubleClickRow(window, "Разминка");
        Assert.That(warmup.IsExpanded, Is.False);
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

    private static void AssertOpenBuiltIn(TypingWorkspaceViewModel workspace, Window window)
    {
        Assert.That(workspace.SelectedNode, Is.InstanceOf<TypingBuiltInTextNodeViewModel>());
        Assert.That(workspace.IsBuiltInTextSelected, Is.True);
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        Assert.That(editor.IsBuiltIn, Is.True);
        Assert.That(editor.Title, Is.EqualTo("Дом и двор"));
        var builtInTree = window.GetVisualDescendants().OfType<TreeView>().Single(tree => tree.Name == "BuiltInTree");
        if (!workspace.IsBuiltInSectionExpanded)
        {
            return;
        }

        Assert.That(builtInTree.SelectedItem, Is.SameAs(workspace.SelectedNode));
        Assert.That(
            builtInTree.GetVisualDescendants().OfType<TreeViewItem>().Any(item =>
                item.IsSelected
                && item.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == "Дом и двор")),
            Is.True);
    }

    private static void ClickRow(Window window, string title) => ClickVisual(window, FindRow(window, title));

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
            .First(button => button.Classes.Contains("typing-section-toggle")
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
}
