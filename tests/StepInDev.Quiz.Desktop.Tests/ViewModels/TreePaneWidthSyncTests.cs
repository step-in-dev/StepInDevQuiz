using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TreePaneWidthSyncTests
{
    [Test]
    public async Task TypingWorkspaceLoad_AppliesSavedTreePaneWidth()
    {
        using var host = new EditorTestHost();
        await host.UiPreferences.Save(UiPreferences.Empty with { TreePaneWidth = 360 });

        await host.Shell.TypingWorkspace.LoadAsync();

        Assert.That(host.Shell.TreePaneWidth, Is.EqualTo(360));
    }

    [Test]
    public async Task EditingTreePaneWidth_ClampsWithoutPersistingUntilFlush()
    {
        using var host = new EditorTestHost();
        await host.Workspace.LoadAsync();

        host.Shell.TreePaneWidth = UiPreferences.MinTreePaneWidth - 10;
        Assert.That(host.Shell.TreePaneWidth, Is.EqualTo(UiPreferences.MinTreePaneWidth));

        host.Shell.TreePaneWidth = UiPreferences.MaxTreePaneWidth + 10;
        Assert.That(host.Shell.TreePaneWidth, Is.EqualTo(UiPreferences.MaxTreePaneWidth));

        host.Shell.TreePaneWidth = double.NaN;
        Assert.That(host.Shell.TreePaneWidth, Is.EqualTo(UiPreferences.DefaultTreePaneWidth));

        host.Shell.TreePaneWidth = 410;
        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(0));
        Assert.That((await host.UiPreferences.Load()).TreePaneWidth, Is.EqualTo(UiPreferences.DefaultTreePaneWidth));

        await host.Shell.FlushOpenWorkspacesAsync();
        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(1));
        Assert.That((await host.UiPreferences.Load()).TreePaneWidth, Is.EqualTo(410));

        await host.Shell.FlushOpenWorkspacesAsync();
        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(1));
    }

    [Test]
    public async Task SwitchingSections_KeepsLiveWidthWithoutPersistingUntilFlush()
    {
        using var host = new EditorTestHost();
        await host.UiPreferences.Save(UiPreferences.Empty with { TreePaneWidth = 300 });
        await host.Workspace.LoadAsync();
        Assert.That(host.Shell.TreePaneWidth, Is.EqualTo(300));

        host.Shell.TreePaneWidth = 440;
        await host.Shell.SelectSectionAsync(WorkspaceSection.Crosswords);
        Assert.That(host.Shell.TreePaneWidth, Is.EqualTo(440));

        await host.Shell.SelectSectionAsync(WorkspaceSection.Typing);
        Assert.That(host.Shell.TreePaneWidth, Is.EqualTo(440));
        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(0));

        await host.Shell.FlushOpenWorkspacesAsync();
        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(1));
        Assert.That((await host.UiPreferences.Load()).TreePaneWidth, Is.EqualTo(440));
    }

    [Test]
    public async Task RevertingTreePaneWidthToLoadedValue_SkipsPersistOnFlush()
    {
        using var host = new EditorTestHost();
        await host.UiPreferences.Save(UiPreferences.Empty with { TreePaneWidth = 300 });
        await host.Workspace.LoadAsync();
        Assert.That(host.Shell.TreePaneWidth, Is.EqualTo(300));

        host.Shell.TreePaneWidth = 410;
        host.Shell.TreePaneWidth = 300;

        await host.Shell.FlushOpenWorkspacesAsync();

        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(0));
        Assert.That((await host.UiPreferences.Load()).TreePaneWidth, Is.EqualTo(300));
    }

    [Test]
    public void EditingTreePaneWidth_WithoutAttachedServices_ClampsWithoutError()
    {
        var shell = new MainViewModel();

        Assert.DoesNotThrow(() => shell.TreePaneWidth = 10);
        Assert.That(shell.TreePaneWidth, Is.EqualTo(UiPreferences.MinTreePaneWidth));
    }

    [Test]
    public async Task FlushOpenWorkspaces_WhenWidthsUnchanged_SkipsPersist()
    {
        using var host = new EditorTestHost();
        await host.Workspace.LoadAsync();

        await host.Shell.FlushOpenWorkspacesAsync();

        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(0));
        Assert.That((await host.UiPreferences.Load()).TreePaneWidth, Is.EqualTo(UiPreferences.DefaultTreePaneWidth));
    }

    [Test]
    public async Task TypingWorkspaceLoad_WhenPreferencesReadFails_StillLoadsLibrary()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(new TypingTextDetails(
            id,
            "Кот",
            TypingLanguage.Ru,
            "Кот сидит на окне.",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow));
        host.UiPreferences.FailNextLoadCount = 1;
        host.UiPreferences.LoadFailureMessage = "Диск недоступен";

        await host.Shell.TypingWorkspace.LoadAsync();

        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));
        Assert.That(
            host.Shell.TypingWorkspace.FindCustomNode(id) is not null,
            Is.True);
        Assert.That(host.Shell.TypingWorkspace.CatalogCode, Is.EqualTo(host.TypingCatalog.Settings.Code));
    }

    [Test]
    public async Task FlushFailure_NotifiesUserAndKeepsPendingEdit()
    {
        using var host = new EditorTestHost();
        await host.Workspace.LoadAsync();
        host.UiPreferences.FailNextUpdateCount = 1;
        host.UiPreferences.UpdateFailureMessage = "Диск недоступен";

        host.Shell.TreePaneWidth = 390;
        Assert.That(host.Notifier.Errors, Is.Empty);
        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(0));

        await host.Shell.FlushOpenWorkspacesAsync();
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        await host.Shell.FlushOpenWorkspacesAsync();
        Assert.That((await host.UiPreferences.Load()).TreePaneWidth, Is.EqualTo(390));
    }

    [Test]
    public async Task WorkspaceLoad_AppliesSavedAttemptsNameColumnWidth()
    {
        using var host = new EditorTestHost();
        await host.UiPreferences.Save(UiPreferences.Empty with { AttemptsNameColumnWidth = 260 });

        await host.Workspace.LoadAsync();

        Assert.That(host.Shell.QuizWorkspace.AttemptsPanel.NameColumnWidth, Is.EqualTo(260));
        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task EditingAttemptsNameColumnWidth_ClampsAndPersistsOnlyOnFlush()
    {
        using var host = new EditorTestHost();
        await host.Workspace.LoadAsync();
        var panel = host.Shell.QuizWorkspace.AttemptsPanel;

        panel.NameColumnWidth = UiPreferences.MinAttemptsNameColumnWidth - 10;
        Assert.That(panel.NameColumnWidth, Is.EqualTo(UiPreferences.MinAttemptsNameColumnWidth));

        panel.NameColumnWidth = UiPreferences.MaxAttemptsNameColumnWidth + 10;
        Assert.That(panel.NameColumnWidth, Is.EqualTo(UiPreferences.MaxAttemptsNameColumnWidth));

        panel.NameColumnWidth = double.NaN;
        Assert.That(panel.NameColumnWidth, Is.EqualTo(UiPreferences.DefaultAttemptsNameColumnWidth));

        panel.NameColumnWidth = 290;
        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(0));

        await host.Shell.FlushOpenWorkspacesAsync();
        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(1));
        Assert.That((await host.UiPreferences.Load()).AttemptsNameColumnWidth, Is.EqualTo(290));
    }

    [Test]
    public async Task FlushOpenWorkspaces_PersistsBothModifiedWidthsInSingleUpdate()
    {
        using var host = new EditorTestHost();
        await host.Workspace.LoadAsync();

        host.Shell.TreePaneWidth = 420;
        host.Shell.QuizWorkspace.AttemptsPanel.NameColumnWidth = 310;
        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(0));

        await host.Shell.FlushOpenWorkspacesAsync();

        Assert.That(host.UiPreferences.UpdateCallCount, Is.EqualTo(1));
        var saved = await host.UiPreferences.Load();
        Assert.That(saved.TreePaneWidth, Is.EqualTo(420));
        Assert.That(saved.AttemptsNameColumnWidth, Is.EqualTo(310));
    }
}
