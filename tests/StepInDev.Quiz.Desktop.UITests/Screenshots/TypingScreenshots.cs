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
        Assert.That(host.Shell.TypingWorkspace.BuiltInItemCount, Is.EqualTo(95));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-default-library"));
    }

    [AvaloniaTest]
    public async Task Shell_TypingSectionTabLabel()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        var labels = window.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToList();
        Assert.That(labels, Does.Contain("Клавиат."));
        Assert.That(labels, Does.Contain("тренажёр"));
        Assert.That(host.Shell.IsTypingSection, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "shell-typing-section-tab"));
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
        var dots = window.GetVisualDescendants().OfType<Border>().Where(b => b.Name == "NotReadyDot").ToList();
        Assert.That(dots.Count(d => d.IsVisible), Is.EqualTo(1));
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
        var emptyState = window.GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(block => block.Text == "Пока нет своих текстов");
        Assert.That(emptyState.IsVisible, Is.True);
        var selectedRow = window.GetVisualDescendants()
            .OfType<TreeView>()
            .Single(tree => tree.Name == "BuiltInTree")
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(block => block.Text == "Школьны перапынак");
        Assert.That(
            selectedRow.GetVisualAncestors().OfType<ScrollViewer>().All(scroller =>
            {
                var local = selectedRow.TranslatePoint(new Point(0, 0), scroller);
                return local is { } inScroller
                    && new Rect(inScroller, selectedRow.Bounds.Size).Intersects(new Rect(scroller.Viewport));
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
        var status = window.GetVisualDescendants().OfType<JoinCodeStatusButton>().Single();
        var codeButton = status.FindControl<Button>("CodeButton")
            ?? throw new AssertionException("CodeButton should be in JoinCodeStatusButton.");
        Assert.That(ToolTip.GetTip(codeButton)?.ToString(), Is.EqualTo("Каталог готов · Копировать код"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-catalog-settings"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_AfterRapidTitleAutosave()
    {
        using var host = new EditorTestHost();
        host.Shell.SaveDebounceOverride = TimeSpan.FromMilliseconds(30);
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
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(rootId));

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);
        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        for (var i = 0; i < 5; i++)
        {
            editor.Title += "a";
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5);
        }

        for (var i = 0; i < 200 && (host.Shell.SaveState != SaveState.Saved || host.TypingTexts.UpdateCallCount == 0); i++)
        {
            await Task.Delay(5);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
        Assert.That(host.TypingTexts.UpdateCallCount, Is.GreaterThan(0));
        var builtInTree = window.GetVisualDescendants().OfType<TreeView>().Single(tree => tree.Name == "BuiltInTree");
        var customTree = window.GetVisualDescendants().OfType<TreeView>().Single(tree => tree.Name == "LibraryTree");
        Assert.That(TopLevelCount(builtInTree), Is.EqualTo(3));
        Assert.That(TopLevelCount(customTree), Is.EqualTo(2));
        Assert.That(host.Shell.TypingWorkspace.FindCustomNode(rootId)!.DisplayTitle, Is.EqualTo("Котaaaaa"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-after-rapid-title-autosave"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_BodyOverLimit()
    {
        using var host = new EditorTestHost();
        host.Shell.SaveDebounceOverride = TimeSpan.FromMilliseconds(15);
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
        for (var i = 0; i < 200 && host.Shell.SaveState != SaveState.Failed; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(5);
        }

        Dispatcher.UIThread.RunJobs();

        Assert.That(editor.IsBodyOverLimit, Is.True);
        Assert.That(editor.IsIntegrityError, Is.True);
        Assert.That(editor.StatsText, Does.Contain("4120 / 4000 зн."));
        Assert.That(editor.HasUnsupportedChars, Is.True);
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Notifier.Errors, Is.Empty);
        Assert.That(window.GetVisualDescendants().OfType<NotificationCard>(), Is.Empty);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-body-over-limit"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_LanguageSwitchBanner()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "English",
            TypingLanguage.Ru,
            "Hello, world! This is an English typing practice sentence.",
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
        Assert.That(editor.HasSuggestedLanguage, Is.True);
        Assert.That(editor.SwitchLanguageLabel, Is.EqualTo("Переключить на EN"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-language-switch"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_FindNextOffLayoutSelectsChar()
    {
        using var host = new EditorTestHost();
        var body = "Привет, e мир! Это тестовая строка.";
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Опечатка",
            TypingLanguage.Ru,
            body,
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
        Assert.That(editor.CanFindNextOffLayout, Is.True);
        editor.FindNextOffLayoutCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var bodyTextBox = window.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name == "BodyTextBox");
        Assert.That(bodyTextBox.SelectedText, Is.EqualTo("e"));
        Assert.That(Math.Min(bodyTextBox.SelectionStart, bodyTextBox.SelectionEnd), Is.EqualTo(body.IndexOf('e')));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-find-next-off-layout"));
    }

    [AvaloniaTest]
    public async Task TypingWorkspace_CatalogSettings_EmptyWarning()
    {
        using var host = new EditorTestHost();
        host.TypingTexts.Seed(new TypingTextDetails(
            Guid.NewGuid(),
            "Черновик",
            TypingLanguage.Ru,
            "Коротко",
            "BBBBBB",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow));
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        catalog.ShowBuiltIn = false;
        catalog.ShowCustom = true;

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        Assert.That(catalog.IsReady, Is.False);
        Assert.That(catalog.HasReadinessIssues, Is.True);
        var status = window.GetVisualDescendants().OfType<JoinCodeStatusButton>().Single();
        var notReady = status.FindControl<Button>("NotReadyButton")
            ?? throw new AssertionException("NotReadyButton should be in JoinCodeStatusButton.");
        Assert.That(notReady.IsVisible, Is.True);
        var notReadyTitle = status.FindControl<TextBlock>("NotReadyTitleText")
            ?? throw new AssertionException("NotReadyTitleText should be in JoinCodeStatusButton.");
        Assert.That(notReadyTitle.Text, Is.EqualTo("Каталог не готов"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-catalog-empty"));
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


    [AvaloniaTest]
    public async Task TypingWorkspace_ControlEditorAndResults()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Контроль скорости",
            TypingLanguage.Ru,
            "Кот сидит на тёплом окне и смотрит на осенний сад.",
            "CTRL01",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            TypingMode.Control,
            AllowHints: false);
        host.TypingTexts.Seed(details);
        var run1Id = Guid.NewGuid();
        var run2Id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        host.TypingRuns.Runs.Add(new TypingRunSummary(run1Id, details.Id, "8А", now.AddMinutes(-15), IsActive: true, 0, null));
        host.TypingRuns.Runs.Add(new TypingRunSummary(run2Id, details.Id, "8Б", now.AddDays(-1), IsActive: false, 0, null));
        host.TypingAttempts.Items.AddRange(
        [
            new TypingAttemptSummary(
                Guid.NewGuid(), "Иванова Мария", Domain.Attempts.QuizAttemptStatus.Submitted,
                now.AddMinutes(-8), now.AddMinutes(-7), now.AddMinutes(-7),
                50, 50, 15_000, 1, 200, 98.0, "ё", "10.0.0.11", "lab-01.school", run1Id),
            new TypingAttemptSummary(
                Guid.NewGuid(), "Петров Алексей", Domain.Attempts.QuizAttemptStatus.Opened,
                now.AddMinutes(-2), null, now.AddSeconds(-5),
                32, 50, null, null, null, null, null, "10.0.0.12", "lab-02.school", run1Id),
            new TypingAttemptSummary(
                Guid.NewGuid(), "Сидорова Анна", Domain.Attempts.QuizAttemptStatus.Submitted,
                now.AddDays(-1), now.AddDays(-1).AddMinutes(1), now.AddDays(-1).AddMinutes(1),
                50, 50, 20_000, 3, 150, 94.3, "т ,", "10.0.0.14", null, run2Id)
        ]);
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        host.Shell.SelectedSection = WorkspaceSection.Typing;
        host.Shell.CurrentPage = host.Shell.TypingWorkspace;
        var window = MainWindowTestHelpers.ShowIsolatedMainWindow(host, 1100, 720);

        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(editor.IsControlMode, Is.True);
        Assert.That(editor.HintsText, Is.EqualTo("Без подсказок"));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-control-editor"));

        editor.SelectResultsTabCommand.Execute(null);
        for (var i = 0; i < 40 && !host.Shell.TypingWorkspace.AttemptsPanel.HasAttempts; i++)
        {
            await Task.Delay(25);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.That(host.Shell.TypingWorkspace.AttemptsPanel.HasAttempts, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-workspace-control-results"));
    }

    [AvaloniaTest]
    public async Task TypingTextEditor_BuiltInMoreMenu_ShowsOnlyCopyUrl()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectBuiltInNodeAsync(host.Shell.TypingWorkspace.FindBuiltInNode("ru-warmup-01")!);
        await WaitForEditor(host);

        var window = new Window
        {
            Width = 800,
            Height = 480,
            Content = new TypingTextEditorView { DataContext = host.Shell.TypingWorkspace.SelectedRightPane }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var moreButton = window.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => string.Equals(ToolTip.GetTip(button) as string, "Ещё", StringComparison.Ordinal));
        var flyout = moreButton.Flyout as MenuFlyout
            ?? throw new AssertionException("More button should use MenuFlyout");

        flyout.ShowAt(moreButton);
        Dispatcher.UIThread.RunJobs();

        var headers = flyout.Items
            .OfType<MenuItem>()
            .Where(item => item.IsVisible)
            .Select(item => item.Header?.ToString())
            .ToList();

        Assert.That(headers, Is.EqualTo(["Копировать адрес"]));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-text-editor-more-menu"));
    }

    [AvaloniaTest]
    public async Task TypingTextEditor_BuiltInNarrowPane()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectBuiltInNodeAsync(
            host.Shell.TypingWorkspace.FindBuiltInNode("ru-warmup-01")!);
        await WaitForEditor(host);

        var window = new Window
        {
            Width = 420,
            Height = 480,
            Content = new TypingTextEditorView { DataContext = host.Shell.TypingWorkspace.SelectedRightPane }
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(editor.IsBuiltIn, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "typing-text-editor-builtin-narrow"));
    }

    private static int TopLevelCount(TreeView tree) =>
        tree.ItemsPanelRoot?.Children.Count
        ?? throw new AssertionException("Дерево должно отрисовать панель элементов.");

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
