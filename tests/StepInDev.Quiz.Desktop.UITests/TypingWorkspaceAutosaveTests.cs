using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.Notifications;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class TypingWorkspaceAutosaveTests
{
    [AvaloniaTest]
    public async Task RapidTitleEdits_DoNotDuplicateTreeViewItems()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var nestedId = Guid.NewGuid();
        var rootId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details(nestedId, "Конспект", folderId));
        host.TypingTexts.Seed(Details(rootId, "Кот", folderId: null));
        await host.Shell.TypingWorkspace.LoadAsync();

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;
        workspace.FilterRuCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        workspace.SelectedNode = workspace.FindCustomNode(rootId);
        await WaitForEditor(workspace, rootId);
        Dispatcher.UIThread.RunJobs();

        var builtInTree = Tree(window, "BuiltInTree");
        var customTree = Tree(window, "CustomTree");
        Assert.That(TopLevelCount(builtInTree), Is.EqualTo(4));
        Assert.That(TopLevelCount(customTree), Is.EqualTo(2));

        var thread = new ThreadFlag();
        var node = workspace.FindCustomNode(rootId)!;
        node.PropertyChanged += (_, _) => TrackUiThread(thread);
        workspace.CustomNodes.CollectionChanged += (_, _) => TrackUiThread(thread);
        workspace.BuiltInNodes.CollectionChanged += (_, _) => TrackUiThread(thread);

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        await RapidTitleEdits(editor, suffix: "a");
        await WaitForSaved(host);

        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
        Assert.That(host.TypingTexts.UpdateCallCount, Is.GreaterThan(0));
        Assert.That(TopLevelCount(builtInTree), Is.EqualTo(4));
        Assert.That(TopLevelCount(customTree), Is.EqualTo(2));
        Assert.That(thread.OffUiThread, Is.False);
        Assert.That(workspace.FindCustomNode(rootId)!.DisplayTitle, Is.EqualTo("Котaaaaa"));
    }

    [AvaloniaTest]
    public async Task RapidTitleEditsWhileSearching_RebuildOnlyCustomTreeOnUiThread()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var nestedId = Guid.NewGuid();
        var rootId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details(nestedId, "Конспект", folderId));
        host.TypingTexts.Seed(Details(rootId, "Дом", folderId: null));
        await host.Shell.TypingWorkspace.LoadAsync();

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;
        workspace.FilterRuCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        workspace.SelectedNode = workspace.FindCustomNode(rootId);
        await WaitForEditor(workspace, rootId);

        workspace.SearchText = "Дом";
        Dispatcher.UIThread.RunJobs();
        var builtInTree = Tree(window, "BuiltInTree");
        var customTree = Tree(window, "CustomTree");
        var builtInCount = TopLevelCount(builtInTree);
        Assert.That(builtInCount, Is.GreaterThan(0));
        Assert.That(TopLevelCount(customTree), Is.EqualTo(1));

        var thread = new ThreadFlag();
        var customChanged = false;
        var builtInChanged = false;
        workspace.CustomNodes.CollectionChanged += (_, _) =>
        {
            customChanged = true;
            TrackUiThread(thread);
        };
        workspace.BuiltInNodes.CollectionChanged += (_, _) =>
        {
            builtInChanged = true;
            TrackUiThread(thread);
        };

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        await RapidTitleEdits(editor, suffix: "a");
        await WaitForSaved(host);

        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
        Assert.That(host.TypingTexts.UpdateCallCount, Is.GreaterThan(0));
        Assert.That(workspace.FindCustomNode(rootId)!.DisplayTitle, Is.EqualTo("Домaaaaa"));
        Assert.That(customChanged, Is.True);
        Assert.That(builtInChanged, Is.False);
        Assert.That(TopLevelCount(builtInTree), Is.EqualTo(builtInCount));
        Assert.That(TopLevelCount(customTree), Is.EqualTo(1));
        Assert.That(thread.OffUiThread, Is.False);
        Assert.That(workspace.HasNoSearchResults, Is.False);
    }

    [AvaloniaTest]
    public async Task RapidTitleEditsWhileSearching_HidesCustomRowWhenTitleStopsMatching()
    {
        using var host = new EditorTestHost();
        var rootId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(rootId, "Кот", folderId: null));
        await host.Shell.TypingWorkspace.LoadAsync();

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var workspace = host.Shell.TypingWorkspace;
        workspace.FilterRuCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        workspace.SelectedNode = workspace.FindCustomNode(rootId);
        await WaitForEditor(workspace, rootId);

        workspace.SearchText = "Кот";
        Dispatcher.UIThread.RunJobs();
        Assert.That(workspace.FindCustomNode(rootId), Is.Not.Null);

        var thread = new ThreadFlag();
        var builtInChanged = false;
        workspace.CustomNodes.CollectionChanged += (_, _) => TrackUiThread(thread);
        workspace.BuiltInNodes.CollectionChanged += (_, _) =>
        {
            builtInChanged = true;
            TrackUiThread(thread);
        };

        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Title = "Пёс";
        Dispatcher.UIThread.RunJobs();
        await RapidTitleEdits(editor, suffix: "a");
        await WaitForSaved(host);

        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
        Assert.That(workspace.FindCustomNode(rootId), Is.Null);
        Assert.That(builtInChanged, Is.False);
        Assert.That(thread.OffUiThread, Is.False);
        Assert.That(workspace.HasNoSearchResults, Is.True);
        Assert.That(window.GetVisualDescendants().OfType<TreeView>().Any(tree => tree.Name == "CustomTree" && tree.IsVisible), Is.False);
    }

    [AvaloniaTest]
    public async Task TitleTextBox_EnforcesMaxTitleLength()
    {
        using var host = new EditorTestHost();
        var rootId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(rootId, "Кот", folderId: null));
        await host.Shell.TypingWorkspace.LoadAsync();

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        host.Shell.TypingWorkspace.SelectedNode = host.Shell.TypingWorkspace.FindCustomNode(rootId);
        await WaitForEditor(host.Shell.TypingWorkspace, rootId);
        Dispatcher.UIThread.RunJobs();

        var titleBox = window.GetVisualDescendants()
            .OfType<TextBox>()
            .Single(box => box.PlaceholderText == "Название текста");
        Assert.That(titleBox.MaxLength, Is.EqualTo(TypingLimits.MaxTitleLength));
        titleBox.Focus();
        titleBox.SelectAll();
        window.KeyTextInput(new string('я', TypingLimits.MaxTitleLength + 10));
        Dispatcher.UIThread.RunJobs();
        Assert.That(titleBox.Text, Has.Length.EqualTo(TypingLimits.MaxTitleLength));
    }

    [AvaloniaTest]
    public async Task WindowUserNotifier_DeduplicatesActiveErrorsAndAllowsReShowAfterClose()
    {
        using var host = new EditorTestHost();
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 640, 480);
        var notifier = new WindowUserNotifier(window);

        notifier.Show("Ошибка", NotificationType.Error);
        notifier.Show("Ошибка", NotificationType.Error);
        notifier.Show("Ошибка", NotificationType.Error);
        await WaitForCards(window, 1);
        Assert.That(Cards(window), Has.Count.EqualTo(1));

        Cards(window)[0].Close();
        await WaitForCards(window, 0);
        await WaitUntilClosedCardsLeave(window);

        notifier.Show("Ошибка", NotificationType.Error);
        await WaitForCards(window, 1);
        Assert.That(Cards(window), Has.Count.EqualTo(1));

        notifier.Show("Ошибка 2", NotificationType.Error);
        notifier.Show("Ошибка 3", NotificationType.Error);
        notifier.Show("Ошибка 4", NotificationType.Error);
        await WaitForCards(window, 3);
        await WaitUntilClosedCardsLeave(window);
        Assert.That(Cards(window), Has.Count.EqualTo(3));

        notifier.Show("Ошибка", NotificationType.Error);
        await WaitForCards(window, 3);
        Assert.That(
            Cards(window).Select(card => card.Content?.ToString()),
            Does.Contain("Ошибка"));

        var manager = window.GetVisualDescendants().OfType<WindowNotificationManager>().Single();
        var adorner = manager.Parent as Panel
            ?? throw new AssertionException("Менеджер уведомлений должен быть на слое adorner.");
        adorner.Children.Remove(manager);
        Dispatcher.UIThread.RunJobs();
        adorner.Children.Add(manager);
        Dispatcher.UIThread.RunJobs();

        notifier.Show("Ошибка", NotificationType.Error);
        await WaitForCards(window, 1);
        Assert.That(Cards(window), Has.Count.EqualTo(1));
    }

    private static List<NotificationCard> Cards(Window window) =>
        window.GetVisualDescendants()
            .OfType<NotificationCard>()
            .Where(card => !card.IsClosed && !card.IsClosing)
            .ToList();

    private static async Task WaitForCards(Window window, int count)
    {
        for (var i = 0; i < 80; i++)
        {
            PumpHeadlessFrames();
            if (Cards(window).Count == count)
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail($"Ожидалось {count} карточек уведомлений, сейчас {Cards(window).Count}.");
    }

    private static async Task WaitUntilClosedCardsLeave(Window window)
    {
        for (var i = 0; i < 80; i++)
        {
            PumpHeadlessFrames();
            if (!window.GetVisualDescendants().OfType<NotificationCard>().Any(card => card.IsClosing || card.IsClosed))
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("Закрывающаяся карточка уведомления не исчезла.");
    }

    private static void PumpHeadlessFrames()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private sealed class ThreadFlag
    {
        private volatile bool _offUiThread;

        public bool OffUiThread
        {
            get => _offUiThread;
            set => _offUiThread = value;
        }
    }

    private static TypingTextDetails Details(Guid id, string title, Guid? folderId) =>
        new(id, title, TypingLanguage.Ru, "Кот сидит на окне.", "AAAAAA", folderId,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

    private static TreeView Tree(Window window, string name) =>
        window.GetVisualDescendants().OfType<TreeView>().Single(tree => tree.Name == name);

    private static int TopLevelCount(TreeView tree) =>
        tree.ItemsPanelRoot?.Children.Count
        ?? throw new AssertionException("Дерево должно отрисовать панель элементов.");

    private static void TrackUiThread(ThreadFlag thread)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            thread.OffUiThread = true;
        }
    }

    private static async Task RapidTitleEdits(TypingTextEditorViewModel editor, string suffix)
    {
        for (var i = 0; i < 5; i++)
        {
            editor.Title += suffix;
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(30);
        }
    }

    private static async Task WaitForSaved(EditorTestHost host)
    {
        await Task.Delay(500);
        Dispatcher.UIThread.RunJobs();
        for (var i = 0; i < 40; i++)
        {
            if (host.Shell.SaveState == SaveState.Saved && host.TypingTexts.UpdateCallCount > 0)
            {
                Dispatcher.UIThread.RunJobs();
                return;
            }

            await Task.Delay(25);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Fail("Автосохранение не завершилось.");
    }

    private static async Task WaitForEditor(TypingWorkspaceViewModel workspace, Guid id)
    {
        for (var i = 0; i < 40; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (workspace.SelectedRightPane is TypingTextEditorViewModel editor && editor.Id == id)
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("Редактор текста не открылся.");
    }
}
