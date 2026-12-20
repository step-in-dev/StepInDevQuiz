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
    public async Task EditingTreePaneWidth_ClampsAndPersistsDebounced()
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
        await WaitUntilAsync(async () => Math.Abs((await host.UiPreferences.Load()).TreePaneWidth - 410) < 0.01);
        Assert.That((await host.UiPreferences.Load()).TreePaneWidth, Is.EqualTo(410));
    }

    [Test]
    public async Task SwitchingSections_BeforeDebounceCompletes_KeepsLiveWidth()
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

        await WaitUntilAsync(async () => Math.Abs((await host.UiPreferences.Load()).TreePaneWidth - 440) < 0.01);
        Assert.That((await host.UiPreferences.Load()).TreePaneWidth, Is.EqualTo(440));
    }

    [Test]
    public void EditingTreePaneWidth_WithoutAttachedServices_ClampsWithoutError()
    {
        var shell = new MainViewModel();

        Assert.DoesNotThrow(() => shell.TreePaneWidth = 10);
        Assert.That(shell.TreePaneWidth, Is.EqualTo(UiPreferences.MinTreePaneWidth));
    }

    [Test]
    public async Task FlushOpenWorkspaces_PersistsDebouncedTreePaneWidthImmediately()
    {
        using var host = new EditorTestHost();
        await host.Workspace.LoadAsync();
        host.Shell.TreePaneWidth = 410;

        await host.Shell.FlushOpenWorkspacesAsync();

        Assert.That((await host.UiPreferences.Load()).TreePaneWidth, Is.EqualTo(410));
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
            host.Shell.TypingWorkspace.CustomNodes.OfType<TypingCustomTextNodeViewModel>().Any(node => node.Id == id),
            Is.True);
        Assert.That(host.Shell.TypingWorkspace.CatalogCode, Is.EqualTo(host.TypingCatalog.Settings.Code));
    }

    [Test]
    public async Task PersistFailure_NotifiesUser()
    {
        using var host = new EditorTestHost();
        await host.Workspace.LoadAsync();
        host.UiPreferences.FailNextUpdateCount = 1;
        host.UiPreferences.UpdateFailureMessage = "Диск недоступен";

        host.Shell.TreePaneWidth = 390;

        await WaitUntilAsync(() => Task.FromResult(host.Notifier.Errors.Any()));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("Condition was not met within 2 seconds.");
    }
}
