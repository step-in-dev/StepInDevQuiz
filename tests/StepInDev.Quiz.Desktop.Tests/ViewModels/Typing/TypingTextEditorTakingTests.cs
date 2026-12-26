using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TypingTextEditorTakingTests
{
    [Test]
    public async Task CustomEditor_ModeAndHintsPersist_AndSyncTreeRow()
    {
        using var host = new EditorTestHost();
        var details = SeedCustomText(host, "Контроль", TypingMode.Practice, allowHints: false);
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(details.Id));
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;

        editor.SetModeCommand.Execute(TypingMode.Control);
        Assert.That(editor.IsControlMode, Is.True);
        Assert.That(editor.ModeText, Is.EqualTo("Контроль"));
        Assert.That(workspace.FindCustomNode(details.Id)!.IsPracticeMode, Is.False);

        editor.SetAllowHintsCommand.Execute(true);
        Assert.That(editor.HintsText, Is.EqualTo("С подсказками"));

        await editor.SaveQuietAsync();
        var saved = host.TypingTexts.Items[details.Id];
        Assert.Multiple(() =>
        {
            Assert.That(saved.Mode, Is.EqualTo(TypingMode.Control));
            Assert.That(saved.AllowHints, Is.True);
        });

        editor.SetModeCommand.Execute(TypingMode.Practice);
        Assert.That(workspace.FindCustomNode(details.Id)!.IsPracticeMode, Is.True);
        await editor.SaveQuietAsync();
        Assert.That(host.TypingTexts.Items[details.Id].Mode, Is.EqualTo(TypingMode.Practice));
    }

    [Test]
    public async Task CustomEditor_SelectResultsTab_FlushesModeChangeBeforeRefreshingPanel()
    {
        using var host = new EditorTestHost();
        var details = SeedCustomText(host, "Диктант", TypingMode.Practice, allowHints: false);
        var runId = Guid.NewGuid();
        host.TypingRuns.Runs.Add(new TypingRunSummary(runId, details.Id, "8А", DateTimeOffset.UtcNow, IsActive: true, 0, null));
        host.TypingAttempts.Items.Add(new TypingAttemptSummary(
            Guid.NewGuid(), "Иванов Иван", QuizAttemptStatus.Submitted,
            DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow, null,
            18, 18, 10_000, 0, 108, 100.0, null, "10.0.0.5", null, runId));

        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(details.Id));
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;

        editor.SetModeCommand.Execute(TypingMode.Control);
        editor.SelectResultsTabCommand.Execute(null);

        await WaitFor(() => host.TypingTexts.Items[details.Id].Mode == TypingMode.Control);
        await WaitFor(() => workspace.AttemptsPanel.HasAttempts);
        Assert.Multiple(() =>
        {
            Assert.That(editor.IsResultsTabSelected, Is.True);
            Assert.That(editor.ResultsTabHeader, Is.EqualTo("Результаты (1)"));
        });
    }

    [Test]
    public async Task CustomEditor_ModeToggleWithIntegrityError_DoesNotFlipTreeIcon()
    {
        using var host = new EditorTestHost();
        var details = SeedCustomText(host, "Лимит", TypingMode.Practice, allowHints: false);
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(details.Id));
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;

        editor.Body = new string('а', TypingLimits.MaxBodyLength + 1);
        Assert.That(editor.IsIntegrityError, Is.True);

        editor.SetModeCommand.Execute(TypingMode.Control);

        Assert.That(workspace.FindCustomNode(details.Id)!.IsPracticeMode, Is.True);
        Assert.That(host.TypingTexts.Items[details.Id].Mode, Is.EqualTo(TypingMode.Practice));
    }

    [Test]
    public async Task CustomEditor_ControlToPracticeAndBack_PreservesAttempts()
    {
        using var host = new EditorTestHost();
        var details = SeedCustomText(host, "Переключение", TypingMode.Control, allowHints: false);
        var runId = Guid.NewGuid();
        host.TypingRuns.Runs.Add(new TypingRunSummary(runId, details.Id, "8А", DateTimeOffset.UtcNow, IsActive: true, 0, null));
        host.TypingAttempts.Items.Add(new TypingAttemptSummary(
            Guid.NewGuid(), "Петров Пётр", QuizAttemptStatus.Submitted,
            DateTimeOffset.UtcNow.AddMinutes(-2), DateTimeOffset.UtcNow, null,
            18, 18, 10_000, 0, 108, 100.0, null, null, null, runId));

        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(details.Id));
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.SelectResultsTabCommand.Execute(null);
        await WaitFor(() => workspace.AttemptsPanel.HasAttempts);

        editor.SetModeCommand.Execute(TypingMode.Practice);
        await editor.SaveQuietAsync();
        await WaitFor(() => workspace.AttemptsPanel.EmptyMessage == AttemptPanelRunStateHelper.CollectionDisabledEmptyMessage);
        Assert.That(host.TypingAttempts.Items, Has.Count.EqualTo(1));

        editor.SetModeCommand.Execute(TypingMode.Control);
        await editor.SaveQuietAsync();
        await WaitFor(() => workspace.AttemptsPanel.HasAttempts);
        Assert.That(workspace.AttemptsPanel.Attempts, Has.Count.EqualTo(1));
    }

    private static int _codeSeq;

    private static TypingTextDetails SeedCustomText(
        EditorTestHost host,
        string title,
        TypingMode mode,
        bool allowHints)
    {
        var now = DateTimeOffset.UtcNow;
        var seq = Interlocked.Increment(ref _codeSeq);
        var code = $"AB{(char)('A' + seq / 8)}{(char)('A' + seq % 8)}EF";
        var details = new TypingTextDetails(
            Guid.NewGuid(), title, TypingLanguage.Ru, "Кот сидит на окне.",
            code, null, now, now, mode, allowHints);
        host.TypingTexts.Seed(details);
        return details;
    }

    private static async Task WaitFor(Func<bool> predicate, int timeoutMs = 2000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!predicate() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(15);
        }

        Assert.That(predicate(), Is.True, "Timed out waiting for condition.");
    }
}
