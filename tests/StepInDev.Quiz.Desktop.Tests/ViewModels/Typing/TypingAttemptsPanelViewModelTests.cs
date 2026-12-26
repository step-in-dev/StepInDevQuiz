using Avalonia.Controls.Notifications;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels.Typing;

[TestFixture]
public sealed class TypingAttemptsPanelViewModelTests
{
    [Test]
    public async Task PracticeText_ShowsQuizDisabledMessageAndHidesToolbar()
    {
        using var host = new EditorTestHost();
        var details = SeedText(host, "Практика", TypingMode.Practice, allowHints: false);
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        editor.SelectResultsTabCommand.Execute(null);
        await WaitFor(() => host.Shell.TypingWorkspace.AttemptsPanel.EmptyMessage == QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage);

        var panel = host.Shell.TypingWorkspace.AttemptsPanel;
        Assert.Multiple(() =>
        {
            Assert.That(panel.ShowToolbar, Is.False);
            Assert.That(panel.HasAttempts, Is.False);
            Assert.That(panel.EmptyMessage, Is.EqualTo("В режиме «Практика» результаты не собираются."));
        });
    }

    [Test]
    public async Task ControlText_LoadsAttemptsSummaryAndSupportsRunsSelectionAndClear()
    {
        using var host = new EditorTestHost();
        var details = SeedText(host, "Контроль", TypingMode.Control, allowHints: false);
        var run1Id = Guid.NewGuid();
        var run2Id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        host.TypingRuns.Runs.Add(new TypingRunSummary(run1Id, details.Id, "8А", now.AddMinutes(-5), IsActive: true, 0, null));
        host.TypingRuns.Runs.Add(new TypingRunSummary(run2Id, details.Id, "8Б", now.AddMinutes(-10), IsActive: false, 0, null));

        var att1 = new TypingAttemptSummary(
            Guid.NewGuid(), "Иванов Иван", QuizAttemptStatus.Submitted,
            now.AddMinutes(-3), now.AddMinutes(-2), now.AddMinutes(-2),
            100, 100, 30_000, 2, 200, 98.0, "о т", "10.0.0.1", "pc-01.local", run1Id);
        var att2 = new TypingAttemptSummary(
            Guid.NewGuid(), "Петрова Анна", QuizAttemptStatus.Opened,
            now.AddMinutes(-1), null, now.AddSeconds(-20),
            64, 100, null, null, null, null, null, "10.0.0.2", null, run1Id);
        var att3 = new TypingAttemptSummary(
            Guid.NewGuid(), "Сидоров Пётр", QuizAttemptStatus.Submitted,
            now.AddMinutes(-8), now.AddMinutes(-7), now.AddMinutes(-7),
            100, 100, 40_000, 4, 150, 96.0, null, "10.0.0.3", null, run2Id);
        host.TypingAttempts.Items.AddRange([att1, att2, att3]);

        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        var panel = host.Shell.TypingWorkspace.AttemptsPanel;
        await WaitFor(() => panel.HasAttempts && panel.Attempts.Count == 2);

        Assert.Multiple(() =>
        {
            Assert.That(panel.ShowToolbar, Is.True);
            Assert.That(panel.TabHeader, Is.EqualTo("Результаты (3)"));
            Assert.That(panel.SummaryText, Is.EqualTo("Завершили: 1 из 2 · Средняя: 200 зн/мин · 98%"));
            Assert.That(panel.Attempts.Single(r => r.Id == att1.Id).SpeedText, Is.EqualTo("200 зн/мин"));
            Assert.That(panel.Attempts.Single(r => r.Id == att1.Id).ErrorsTooltipText, Is.EqualTo("Чаще ошибались: о т"));
            Assert.That(panel.Attempts.Single(r => r.Id == att2.Id).StatusText, Is.EqualTo("Печатает · 64%"));
            Assert.That(panel.Attempts.Single(r => r.Id == att1.Id).ClientComputerText, Is.EqualTo("pc-01"));
        });

        panel.ToggleRowSelection(panel.Attempts[0], isShiftHeld: false);
        Assert.That(panel.ShowSelectionBar, Is.True);
        await panel.MoveAttemptsToRunAsync([att1.Id], run2Id);
        Assert.That(host.TypingAttempts.Items.Single(a => a.Id == att1.Id).RunId, Is.EqualTo(run2Id));

        panel.ConfirmAsync = (_, _) => Task.FromResult(true);
        await panel.ClearAttemptsCommand.ExecuteAsync(null);
        Assert.That(host.TypingAttempts.DeleteByTextCallCount, Is.EqualTo(1));
        Assert.That(panel.HasAttempts, Is.False);
    }

    [Test]
    public async Task TypingCatalogSettings_ExcludesControlTextsFromCounts()
    {
        using var host = new EditorTestHost();
        SeedText(host, "Практика 1", TypingMode.Practice, allowHints: false);
        SeedText(host, "Контроль 1", TypingMode.Control, allowHints: false);

        var catalog = new TypingCatalogSettingsViewModel(host.Shell, host.Shell.TypingWorkspace);
        await catalog.LoadAsync();

        Assert.That(catalog.CustomOptionLabel, Is.EqualTo("Мои тексты (1)"));
    }

    [Test]
    public async Task BuiltInEditor_DoesNotShowResultsTabOrControlMode()
    {
        using var host = new EditorTestHost();
        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectBuiltInNodeAsync(host.Shell.TypingWorkspace.FindBuiltInNode("be-warmup-01")!);

        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        editor.SelectResultsTabCommand.Execute(null);
        editor.SetModeCommand.Execute(TypingMode.Control);

        Assert.Multiple(() =>
        {
            Assert.That(editor.IsCustom, Is.False);
            Assert.That(editor.IsResultsTabSelected, Is.False);
            Assert.That(editor.Mode, Is.EqualTo(TypingMode.Practice));
            Assert.That(editor.IsControlMode, Is.False);
        });
    }

    [Test]
    public async Task ControlText_SubmittedRowWithoutScores_DoesNotThrowInSummary()
    {
        using var host = new EditorTestHost();
        var details = SeedText(host, "Контроль", TypingMode.Control, allowHints: false);
        var runId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        host.TypingRuns.Runs.Add(new TypingRunSummary(runId, details.Id, "8А", now.AddMinutes(-5), IsActive: true, 0, null));
        host.TypingAttempts.Items.Add(new TypingAttemptSummary(
            Guid.NewGuid(), "Без оценки", QuizAttemptStatus.Submitted,
            now.AddMinutes(-3), now.AddMinutes(-2), now.AddMinutes(-2),
            10, 10, 5_000, 0, Cpm: null, Accuracy: null, null, "10.0.0.1", null, runId));

        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        var panel = host.Shell.TypingWorkspace.AttemptsPanel;
        await WaitFor(() => panel.HasAttempts && panel.Attempts.Count == 1);
        Assert.That(panel.SummaryText, Is.EqualTo("Завершили: 1 из 1"));
    }

    [Test]
    public void TypingTextNode_NotReadyWithAttempts_KeepsLastAttemptInToolTip()
    {
        var now = new DateTimeOffset(2026, 12, 26, 10, 30, 0, TimeSpan.Zero);
        var entry = new TypingTextLibraryEntry(
            Guid.NewGuid(),
            "Текст",
            TypingLanguage.Ru,
            "ABC123",
            null,
            0,
            0,
            IsReady: false,
            now.AddHours(-1),
            now,
            TypingMode.Control,
            LastAttemptAt: now);
        var node = new TypingTextNodeViewModel(entry);

        Assert.Multiple(() =>
        {
            Assert.That(node.ToolTipText, Does.Contain("Не готов к прохождению"));
            Assert.That(node.ToolTipText, Does.Contain("Проведён:"));
        });
    }

    [Test]
    public async Task SwitchingBetweenCustomTexts_PreservesResultsTabSelection()
    {
        using var host = new EditorTestHost();
        var first = SeedText(host, "Первый", TypingMode.Control, allowHints: false);
        var second = SeedText(host, "Второй", TypingMode.Control, allowHints: false);

        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(first.Id));
        var firstEditor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        firstEditor.SelectResultsTabCommand.Execute(null);
        Assert.That(firstEditor.IsResultsTabSelected, Is.True);

        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(second.Id));
        var secondEditor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.That(secondEditor.IsResultsTabSelected, Is.True);
    }

    [Test]
    public async Task OpeningBuiltInFromResultsTab_KeepsTextTabVisible()
    {
        using var host = new EditorTestHost();
        var custom = SeedText(host, "Контроль", TypingMode.Control, allowHints: false);

        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(custom.Id));
        var customEditor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        customEditor.SelectResultsTabCommand.Execute(null);
        Assert.That(customEditor.IsResultsTabSelected, Is.True);

        await host.Shell.TypingWorkspace.SelectBuiltInNodeAsync(host.Shell.TypingWorkspace.FindBuiltInNode("be-warmup-01")!);
        var builtInEditor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;
        Assert.Multiple(() =>
        {
            Assert.That(builtInEditor.IsResultsTabSelected, Is.False);
            Assert.That(builtInEditor.IsTextTabSelected, Is.True);
        });
    }

    [Test]
    public async Task CancelingDeleteOnOpenText_KeepsTabSwitchingWorking()
    {
        using var host = new EditorTestHost();
        var custom = SeedText(host, "Контроль", TypingMode.Control, allowHints: false);

        await host.Shell.TypingWorkspace.LoadAsync();
        var node = host.Shell.TypingWorkspace.FindCustomNode(custom.Id)!;
        await host.Shell.TypingWorkspace.SelectNodeAsync(node);
        var editor = (TypingTextEditorViewModel)host.Shell.TypingWorkspace.SelectedRightPane!;

        host.Shell.TypingWorkspace.ConfirmAsync = (_, _) => Task.FromResult(false);
        await host.Shell.TypingWorkspace.DeleteSelectedCommand.ExecuteAsync(null);

        var changed = new List<string?>();
        editor.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        editor.SelectResultsTabCommand.Execute(null);
        Assert.Multiple(() =>
        {
            Assert.That(editor.IsResultsTabSelected, Is.True);
            Assert.That(editor.IsTextTabSelected, Is.False);
            Assert.That(changed, Does.Contain(nameof(TypingTextEditorViewModel.IsResultsTabSelected)));
            Assert.That(changed, Does.Contain(nameof(TypingTextEditorViewModel.IsTextTabSelected)));
        });
    }

    [Test]
    public async Task LoadErrorOnSwitch_ShowsErrorInsteadOfPracticeMessage()
    {
        using var host = new EditorTestHost();
        var details = SeedText(host, "Контроль", TypingMode.Control, allowHints: false);
        host.TypingAttempts.NextTakingSettingsError = new IOException("База недоступна");

        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        var panel = host.Shell.TypingWorkspace.AttemptsPanel;
        await WaitFor(() => panel.EmptyMessage.Contains("База недоступна", StringComparison.Ordinal));
        Assert.That(panel.EmptyMessage, Is.Not.EqualTo(QuizAttemptsPanelViewModel.CollectionDisabledEmptyMessage));
    }

    [Test]
    public void OpenedAttempt_ShowsDashInDisplayTimeAndKeepsOpenedAtInTooltip()
    {
        var openedAt = new DateTimeOffset(2026, 12, 26, 9, 0, 0, TimeSpan.Zero);
        var summary = new TypingAttemptSummary(
            Guid.NewGuid(), "Иванов Иван", QuizAttemptStatus.Opened,
            openedAt, SubmittedAt: null, openedAt.AddSeconds(5),
            12, 100, null, null, null, null, null, "10.0.0.1", null, Guid.NewGuid());
        var row = new TypingAttemptRowViewModel(summary);

        Assert.Multiple(() =>
        {
            Assert.That(row.DisplayTimeText, Is.EqualTo("—"));
            Assert.That(row.TimeTooltipText, Does.Contain("Открыт:"));
        });
    }

    [Test]
    public async Task TypingCatalogSettings_WhenOnlyControlTextsExist_ShowsZeroInsteadOfEmpty()
    {
        using var host = new EditorTestHost();
        SeedText(host, "Контроль 1", TypingMode.Control, allowHints: false);

        var catalog = new TypingCatalogSettingsViewModel(host.Shell, host.Shell.TypingWorkspace);
        await catalog.LoadAsync();

        Assert.That(catalog.CustomOptionLabel, Is.EqualTo("Мои тексты (0)"));
    }

    [Test]
    public async Task RenameAttemptCommand_UsesPromptTextAsyncAndRefreshesRow()
    {
        using var host = new EditorTestHost();
        var details = SeedText(host, "Контроль", TypingMode.Control, allowHints: false);
        var runId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        host.TypingRuns.Runs.Add(new TypingRunSummary(runId, details.Id, "8А", now, IsActive: true, 0, null));
        var attempt = new TypingAttemptSummary(
            Guid.NewGuid(), "Иванов", QuizAttemptStatus.Submitted,
            now.AddMinutes(-2), now.AddMinutes(-1), now.AddMinutes(-1),
            100, 100, 30_000, 1, 200, 99.0, null, "10.0.0.1", null, runId);
        host.TypingAttempts.Items.Add(attempt);

        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        var panel = host.Shell.TypingWorkspace.AttemptsPanel;
        await WaitFor(() => panel.HasAttempts && panel.Attempts.Count == 1);

        int capturedMaxLength = 0;
        panel.PromptTextAsync = (_, _, initial, _, maxLength) =>
        {
            capturedMaxLength = maxLength;
            Assert.That(initial, Is.EqualTo("Иванов"));
            return Task.FromResult<string?>("  Петров Пётр  ");
        };

        await panel.RenameAttemptCommand.ExecuteAsync(panel.Attempts[0]);

        Assert.Multiple(() =>
        {
            Assert.That(capturedMaxLength, Is.EqualTo(QuizAttemptLimits.FullNameMaxLength));
            Assert.That(host.TypingAttempts.RenameCallCount, Is.EqualTo(1));
            Assert.That(panel.Attempts[0].FullName, Is.EqualTo("Петров Пётр"));
        });
    }

    [Test]
    public async Task DeleteAttemptCommand_WhenServiceThrows_ShowsErrorToast()
    {
        using var host = new EditorTestHost();
        var details = SeedText(host, "Контроль", TypingMode.Control, allowHints: false);
        var runId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        host.TypingRuns.Runs.Add(new TypingRunSummary(runId, details.Id, "8А", now, IsActive: true, 0, null));
        host.TypingAttempts.Items.Add(new TypingAttemptSummary(
            Guid.NewGuid(), "Иванов", QuizAttemptStatus.Submitted,
            now.AddMinutes(-2), now.AddMinutes(-1), now.AddMinutes(-1),
            100, 100, 30_000, 1, 200, 99.0, null, "10.0.0.1", null, runId));
        host.TypingAttempts.DeleteAttemptException = new IOException("Сбой удаления");

        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(details.Id));

        var panel = host.Shell.TypingWorkspace.AttemptsPanel;
        await WaitFor(() => panel.HasAttempts && panel.Attempts.Count == 1);

        panel.ConfirmAsync = (_, _) => Task.FromResult(true);
        await panel.DeleteAttemptCommand.ExecuteAsync(panel.Attempts[0]);

        Assert.Multiple(() =>
        {
            Assert.That(host.Notifier.Notifications, Has.Count.EqualTo(1));
            Assert.That(host.Notifier.Notifications[0].Type, Is.EqualTo(NotificationType.Error));
            Assert.That(host.Notifier.Notifications[0].Message, Does.Contain("Не удалось удалить результат"));
            Assert.That(host.Notifier.Notifications[0].Message, Does.Contain("Сбой удаления"));
        });
    }

    [Test]
    public async Task MoveAttemptsToNewRunAsync_WhenOwnerSwitchesInFlight_DoesNotSelectNewRun()
    {
        using var host = new EditorTestHost();
        var first = SeedText(host, "Первый", TypingMode.Control, allowHints: false);
        var second = SeedText(host, "Второй", TypingMode.Control, allowHints: false);
        var firstRunId = Guid.NewGuid();
        var secondRunId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        host.TypingRuns.Runs.Add(new TypingRunSummary(firstRunId, first.Id, "8А", now, IsActive: true, 0, null));
        host.TypingRuns.Runs.Add(new TypingRunSummary(secondRunId, second.Id, "9Б", now, IsActive: true, 0, null));
        var attempt = new TypingAttemptSummary(
            Guid.NewGuid(), "Иванов", QuizAttemptStatus.Submitted,
            now.AddMinutes(-2), now.AddMinutes(-1), now.AddMinutes(-1),
            100, 100, 30_000, 1, 200, 99.0, null, "10.0.0.1", null, firstRunId);
        host.TypingAttempts.Items.Add(attempt);

        await host.Shell.TypingWorkspace.LoadAsync();
        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(first.Id));
        var panel = host.Shell.TypingWorkspace.AttemptsPanel;
        await WaitFor(() => panel.RunsController.SelectedRunId == firstRunId && panel.Attempts.Count == 1);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.TypingRuns.OnBeforeMoveAttemptsToNewRun = async () =>
        {
            entered.TrySetResult();
            await release.Task;
        };

        var moveTask = panel.MoveAttemptsToNewRunAsync([attempt.Id], "Новая группа");
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await host.Shell.TypingWorkspace.SelectNodeAsync(host.Shell.TypingWorkspace.FindCustomNode(second.Id));
        await WaitFor(() => panel.RunsController.SelectedRunId == secondRunId);

        release.SetResult();
        await moveTask;

        var newRunId = host.TypingRuns.Runs.Single(run => run.Name == "Новая группа").Id;
        Assert.Multiple(() =>
        {
            Assert.That(panel.RunsController.SelectedRunId, Is.EqualTo(secondRunId));
            Assert.That(panel.RunsController.SelectedRunId, Is.Not.EqualTo(newRunId));
        });
    }

    private static TypingTextDetails SeedText(EditorTestHost host, string title, TypingMode mode, bool allowHints)
    {
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            title,
            TypingLanguage.Ru,
            "Привет, мир! Это проверочный текст для печати.",
            Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            mode,
            allowHints);
        host.TypingTexts.Seed(details);
        return details;
    }

    private static async Task WaitFor(Func<bool> predicate)
    {
        for (var i = 0; i < 60; i++)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.That(predicate(), Is.True, "Timed out waiting for async panel update.");
    }
}
