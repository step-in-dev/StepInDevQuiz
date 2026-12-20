using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

[TestFixture]
public sealed class TypingScreenshots
{
    [AvaloniaTest]
    public async Task TypingWorkspace_DefaultLibrary()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        Assert.That(host.Shell.TypingWorkspace.ShowCustomEmptyState, Is.True);
        Assert.That(host.Shell.TypingWorkspace.BuiltInItemCount, Is.EqualTo(60));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-default-library"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_CustomFoldersAndDrafts()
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
        var draftId = Guid.NewGuid();
        host.TypingTexts.Seed(new TypingTextDetails(
            draftId,
            "Черновик",
            TypingLanguage.Ru,
            "Коротко",
            "BBBBBB",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow));
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(draftId));

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        Assert.That(host.Shell.TypingWorkspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(editor.IsReady, Is.False);
        var status = window.GetVisualDescendants().OfType<JoinCodeStatusButton>().Single();
        var notReady = status.FindControl<Button>("NotReadyButton")
            ?? throw new AssertionException("NotReadyButton should be in JoinCodeStatusButton.");
        Assert.That(notReady.IsVisible, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-custom-folders"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_CustomEditorNormalizeBanner()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Черновик",
            TypingLanguage.Ru,
            "«Кот сидит на окне» — тире…",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        host.TypingTexts.Seed(details);
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        Assert.That(host.Shell.IsTypingSection, Is.True);
        Assert.That(host.Shell.TypingWorkspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(editor.HasUnsupportedChars, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-normalize-banner"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_MixedDraftNormalizeBanner()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Смешанный",
            TypingLanguage.Ru,
            "Кот’ Hello!!!!",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        host.TypingTexts.Seed(details);
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(editor.CanNormalizeForKeyboard, Is.True);
        Assert.That(
            editor.UnsupportedCharsSummary,
            Does.Contain("затем уберите оставшиеся символы или смените язык текста."));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-mixed-normalize-banner"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_BuiltInPreview()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectBuiltInNodeAsync(host.Shell.TypingWorkspace.FindBuiltInNode("be-warmup-01")!);
        await WaitForEditor(host);

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(editor.IsBuiltIn, Is.True);
        var belarusian = host.Shell.TypingWorkspace.BuiltInRoots
            .OfType<LibraryBuiltInGroupNodeViewModel>()
            .Single(node => node.Title == "Беларуская");
        Assert.That(belarusian.IsExpanded, Is.True);
        Assert.That(
            belarusian.Items.OfType<LibraryBuiltInGroupNodeViewModel>()
                .Single(node => node.Title == "Разминка")
                .IsExpanded,
            Is.True);
        var customHeader = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(block => block.Text == "МОИ ТЕКСТЫ");
        Assert.That(customHeader.IsVisible, Is.True);
        var headerOnWindow = customHeader.TranslatePoint(new Point(0, 0), window);
        Assert.That(headerOnWindow, Is.Not.Null);
        Assert.That(headerOnWindow!.Value.Y, Is.GreaterThan(0).And.LessThan(window.Bounds.Height));
        var emptyState = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(block => block.Text == "Пока нет своих текстов");
        Assert.That(emptyState.IsVisible, Is.True);
        var emptyOnWindow = emptyState.TranslatePoint(new Point(0, 0), window);
        Assert.That(emptyOnWindow, Is.Not.Null);
        Assert.That(emptyOnWindow!.Value.Y, Is.GreaterThan(headerOnWindow.Value.Y));
        Assert.That(
            emptyState.GetVisualAncestors().OfType<ScrollViewer>().All(scroller =>
            {
                var local = emptyState.TranslatePoint(new Point(0, 0), scroller);
                return local is { } inScroller
                    && new Rect(inScroller, emptyState.Bounds.Size).Intersects(new Rect(scroller.Viewport));
            }),
            Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-built-in-preview"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_CatalogSettings()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectCatalogCommand.ExecuteAsync(null);

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        Assert.That(
            host.Shell.TypingWorkspace.SelectedRightPane,
            Is.InstanceOf<TypingCatalogSettingsViewModel>());
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-catalog-settings"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_FilteredLanguageKeepsCustomFolders()
    {
        using var host = new EditorTestHost();
        var schoolId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(schoolId, "Школа", DateTimeOffset.UtcNow));
        host.TypingFolders.Seed(new TypingFolderSummary(classId, "6А", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(new TypingTextDetails(
            Guid.NewGuid(),
            "Конспект",
            TypingLanguage.Ru,
            "Кот сидит на окне.",
            "AAAAAA",
            schoolId,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow));
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.TypingWorkspace.FilterEnCommand.Execute(null);
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindFolderNode(classId));

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        Dispatcher.UIThread.RunJobs();

        var school = host.Shell.TypingWorkspace.TreeRoots.OfType<LibraryFolderNodeViewModel>()
            .Single(node => node.Name == "Школа");
        var classroom = host.Shell.TypingWorkspace.TreeRoots.OfType<LibraryFolderNodeViewModel>()
            .Single(node => node.Name == "6А");
        Assert.That(school.ItemCount, Is.EqualTo(0));
        Assert.That(classroom.ItemCount, Is.EqualTo(0));
        Assert.That(host.Shell.TypingWorkspace.SelectedNode, Is.SameAs(classroom));
        AssertFolderRowOnScreen(window, "Школа", "0");
        AssertFolderRowOnScreen(window, "6А", "0");
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-filtered-en-folders"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_FilteredRuBuiltIn()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.TypingWorkspace.FilterRuCommand.Execute(null);
        await host.Shell.TypingWorkspace.SelectBuiltInNodeAsync(host.Shell.TypingWorkspace.FindBuiltInNode("ru-warmup-01")!);
        await WaitForEditor(host);

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(editor.IsBuiltIn, Is.True);
        Assert.That(editor.Title, Is.EqualTo("Дом и двор"));
        Assert.That(
            EnumerateLibrary(host.Shell.TypingWorkspace.BuiltInRoots)
                .OfType<TypingBuiltInItemNodeViewModel>()
                .All(node => !node.HasBadge),
            Is.True);
        Assert.That(
            host.Shell.TypingWorkspace.BuiltInRoots.OfType<LibraryBuiltInGroupNodeViewModel>()
                .Any(node => node.IsPrimaryGroup),
            Is.False);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-filtered-ru"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_AfterRapidTitleAutosave()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var rootId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(new TypingTextDetails(
            Guid.NewGuid(), "Конспект", TypingLanguage.Ru, "Кот сидит на окне.", "AAAAAA", folderId,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(new TypingTextDetails(
            rootId, "Кот", TypingLanguage.Ru, "Кот сидит на окне.", "BBBBBB", null,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.TypingWorkspace.FilterRuCommand.Execute(null);
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(rootId));

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        for (var i = 0; i < 5; i++)
        {
            editor.Title += "a";
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(30);
        }

        await Task.Delay(500);
        Dispatcher.UIThread.RunJobs();
        for (var i = 0; i < 40 && (host.Shell.SaveState != SaveState.Saved || host.TypingTexts.UpdateCallCount == 0); i++)
        {
            await Task.Delay(25);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
        Assert.That(host.TypingTexts.UpdateCallCount, Is.GreaterThan(0));
        var builtInTree = window.GetVisualDescendants().OfType<TreeView>().Single(tree => tree.Name == "BuiltInTree");
        var customTree = window.GetVisualDescendants().OfType<TreeView>().Single(tree => tree.Name == "LibraryTree");
        Assert.That(TopLevelCount(builtInTree), Is.EqualTo(4));
        Assert.That(TopLevelCount(customTree), Is.EqualTo(2));
        Assert.That(host.Shell.TypingWorkspace.FindCustomNode(rootId)!.DisplayTitle, Is.EqualTo("Котaaaaa"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-after-rapid-title-autosave"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_BodyOverLimit()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Длинный",
            TypingLanguage.Ru,
            "Кот сидит на окне.",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        host.TypingTexts.Seed(details);
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        editor.Body = new string('а', TypingLimits.MaxBodyLength + 120);
        Dispatcher.UIThread.RunJobs();
        await Task.Delay(350);
        Dispatcher.UIThread.RunJobs();

        Assert.That(editor.IsBodyOverLimit, Is.True);
        Assert.That(editor.StatsText, Does.Contain("4120 / 4000 зн."));
        Assert.That(editor.HasUnsupportedChars, Is.True);
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Notifier.Errors, Is.Empty);
        Assert.That(window.GetVisualDescendants().OfType<NotificationCard>(), Is.Empty);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-body-over-limit"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_DeleteOverLimitDraft_ClearsSaveStatus()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Длинный",
            TypingLanguage.Ru,
            "Кот сидит на окне.",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        host.TypingTexts.Seed(details);
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        editor.Body = new string('а', TypingLimits.MaxBodyLength + 1);
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));

        host.Shell.TypingWorkspace.ConfirmAsync = (_, _) => Task.FromResult(true);
        await host.Shell.TypingWorkspace.DeleteSelectedCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Shell.TypingWorkspace.SelectedRightPane, Is.Null);
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Idle));
        Assert.That(host.Shell.SaveStatusText, Is.Empty);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-after-over-limit-delete"));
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

    private static int TopLevelCount(TreeView tree) =>
        tree.ItemsPanelRoot?.Children.Count
        ?? throw new AssertionException("Дерево должно отрисовать панель элементов.");

    private static void AssertFolderRowOnScreen(Window window, string name, string count)
    {
        var row = window.GetVisualDescendants()
            .OfType<TreeViewItem>()
            .Single(item => item.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == name)
                && item.GetVisualDescendants().OfType<TreeViewItem>()
                    .All(child => !child.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == name)));
        Assert.That(row.IsVisible, Is.True);
        var origin = row.TranslatePoint(new Point(0, 0), window);
        Assert.That(origin, Is.Not.Null);
        Assert.That(origin!.Value.Y, Is.GreaterThan(0).And.LessThan(window.Bounds.Height));
        Assert.That(
            row.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == name && block.IsVisible),
            Is.True);
        Assert.That(
            row.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == count && block.IsVisible),
            Is.True);
    }

    private static async Task WaitForEditor(EditorTestHost host)
    {
        for (var i = 0; i < 20; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (host.Shell.TypingWorkspace.SelectedRightPane is TypingTextEditorViewModel)
            {
                return;
            }

            await Task.Delay(25);
        }
    }
}
