using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TypingCatalogSettingsViewModelTests
{
    [Test]
    public async Task LeavingCatalogWithoutChanges_DoesNotSaveOrShowSavedStatus()
    {
        using var host = new EditorTestHost();
        var customId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(customId, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);

        Assert.That(host.TypingCatalog.UpdateCallCount, Is.EqualTo(0));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Idle));

        await workspace.SelectNodeAsync(workspace.FindCustomNode(customId));

        Assert.That(host.TypingCatalog.UpdateCallCount, Is.EqualTo(0));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Idle));
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());

        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        Assert.That(host.TypingCatalog.UpdateCallCount, Is.EqualTo(0));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Idle));

        await workspace.SelectBuiltInNodeAsync(workspace.FindBuiltInNode("ru-warmup-01")!);

        Assert.That(host.TypingCatalog.UpdateCallCount, Is.EqualTo(0));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Idle));
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).IsBuiltIn, Is.True);
    }

    [Test]
    public async Task LeavingCatalogAfterAutosaveCompleted_DoesNotSaveAgain()
    {
        using var host = new EditorTestHost();
        var customId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(customId, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;

        catalog.EnableEn = false;
        await WaitUntilAsync(() =>
            host.TypingCatalog.UpdateCallCount == 1 && host.Shell.SaveState == SaveState.Saved);

        host.Shell.ResetSaveStatus();
        await workspace.SelectNodeAsync(workspace.FindCustomNode(customId));

        Assert.That(host.TypingCatalog.UpdateCallCount, Is.EqualTo(1));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Idle));
        Assert.That(host.TypingCatalog.Settings.EnableEn, Is.False);
    }

    [Test]
    public async Task TogglingCheckbox_UpdatesSummaryImmediatelyAndFlushesOnNavigation()
    {
        using var host = new EditorTestHost();
        var customId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(customId, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;
        var before = catalog.AvailableCount;

        catalog.EnableRu = false;

        Assert.That(catalog.AvailableCount, Is.LessThan(before));
        Assert.That(catalog.SummaryText, Is.EqualTo($"Доступно текстов: {catalog.AvailableCount}"));
        Assert.That(host.TypingCatalog.UpdateCallCount, Is.EqualTo(0));

        await workspace.SelectNodeAsync(workspace.FindCustomNode(customId));

        Assert.That(host.TypingCatalog.UpdateCallCount, Is.EqualTo(1));
        Assert.That(host.TypingCatalog.Settings.EnableRu, Is.False);
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
    }

    [Test]
    public async Task RapidCheckboxToggles_CoalesceIntoSingleDebouncedSave()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;

        catalog.EnableRu = false;
        catalog.EnableEn = false;
        catalog.ShowCustom = true;

        await WaitUntilAsync(() =>
            host.TypingCatalog.UpdateCallCount == 1 && host.Shell.SaveState == SaveState.Saved);

        Assert.That(host.TypingCatalog.UpdateCallCount, Is.EqualTo(1));
        Assert.That(host.TypingCatalog.Settings.EnableRu, Is.False);
        Assert.That(host.TypingCatalog.Settings.EnableEn, Is.False);
        Assert.That(host.TypingCatalog.Settings.ShowCustom, Is.True);
        Assert.That(host.TypingCatalog.Settings.EnableBe, Is.True);
        Assert.That(host.TypingCatalog.Settings.ShowBuiltIn, Is.True);
    }

    [Test]
    public async Task DeletingFolderWhileCatalogOpen_RefreshesAvailableCount()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        var customId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Школа", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(Details(customId, "Кот", "Кот сидит на окне.", folderId: folderId));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;
        catalog.ShowCustom = true;
        await WaitUntilAsync(() =>
            host.TypingCatalog.UpdateCallCount == 1 && host.Shell.SaveState == SaveState.Saved);
        var withCustom = catalog.AvailableCount;
        Assert.That(withCustom, Is.GreaterThan(60));

        await workspace.SelectNodeAsync(workspace.FindFolderNode(folderId));
        workspace.ConfirmAsync = (_, _) => Task.FromResult(true);
        await workspace.DeleteSelectedCommand.ExecuteAsync(null);

        Assert.That(workspace.SelectedRightPane, Is.SameAs(catalog));
        Assert.That(host.TypingTexts.Items.ContainsKey(customId), Is.False);
        Assert.That(catalog.AvailableCount, Is.EqualTo(withCustom - 1));

        catalog.ShowBuiltIn = false;
        Assert.That(catalog.AvailableCount, Is.EqualTo(0));
        Assert.That(catalog.HasAvailableTexts, Is.False);
    }

    [Test]
    public async Task RegenerateCode_FlushesPendingSettingsFirst()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;
        var originalCode = catalog.Code;
        catalog.ConfirmAsync = (_, _) => Task.FromResult(true);
        catalog.EnableEn = false;

        await catalog.RegenerateCodeCommand.ExecuteAsync(null);

        Assert.That(host.TypingCatalog.UpdateCallCount, Is.EqualTo(1));
        Assert.That(host.TypingCatalog.Settings.EnableEn, Is.False);
        Assert.That(catalog.Code, Is.Not.EqualTo(originalCode));
        Assert.That(workspace.CatalogCode, Is.EqualTo(catalog.Code));
        Assert.That(host.Notifier.Successes, Does.Contain("Код обновлён"));
    }

    [Test]
    public async Task FailedSave_KeepsDirtyDeduplicatesToastAndRecoversOnRetry()
    {
        using var host = new EditorTestHost();
        var customId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(customId, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;
        host.TypingCatalog.FailUpdates = true;
        catalog.EnableEn = false;
        await WaitUntilAsync(() => host.Shell.SaveState == SaveState.Failed);

        await workspace.SelectNodeAsync(workspace.FindCustomNode(customId));

        Assert.That(workspace.SelectedRightPane, Is.SameAs(catalog));
        Assert.That(catalog.EnableEn, Is.False);
        Assert.That(host.TypingCatalog.Settings.EnableEn, Is.True);
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Не удалось сохранить каталог."]));

        host.TypingCatalog.FailUpdates = false;
        await workspace.SelectNodeAsync(workspace.FindCustomNode(customId));

        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        Assert.That(host.TypingCatalog.Settings.EnableEn, Is.False);
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
    }

    private static TypingTextDetails Details(
        Guid id,
        string title,
        string body,
        TypingLanguage language = TypingLanguage.Ru,
        Guid? folderId = null) =>
        new(id, title, language, body, "AAAAAA", folderId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.Fail("Условие не выполнилось.");
    }
}
