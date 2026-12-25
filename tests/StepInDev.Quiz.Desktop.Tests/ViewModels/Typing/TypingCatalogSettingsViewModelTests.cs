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
    public async Task TogglingCheckbox_FlushesOnNavigation()
    {
        using var host = new EditorTestHost();
        var customId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(customId, "Кот", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;

        catalog.EnableRu = false;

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

    [Test]
    public async Task LiveCountsAndEmptyStates_UpdateReadinessAndGateShareCommands()
    {
        using var host = new EditorTestHost();
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Готовый", "Кот сидит на окне."));
        host.TypingTexts.Seed(Details(Guid.NewGuid(), "Черновик", "Коротко"));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;

        Assert.That(catalog.BuiltInOptionLabel, Is.EqualTo("Встроенные тексты (60)"));
        Assert.That(catalog.CustomOptionLabel, Is.EqualTo("Мои тексты (готово 1 из 2)"));
        Assert.That(catalog.SummaryText, Is.EqualTo("Сейчас в каталоге: 60 текстов (RU: 20, EN: 20, BE: 20)"));
        Assert.That(catalog.IsReady, Is.True);
        Assert.That(catalog.OpenInBrowserCommand.CanExecute(null), Is.True);
        Assert.That(catalog.CopyUrlCommand.CanExecute(null), Is.True);

        catalog.EnableRu = false;
        catalog.EnableEn = false;
        catalog.EnableBe = false;
        Assert.That(catalog.IsReady, Is.False);
        Assert.That(catalog.EmptyWarningText, Is.EqualTo("Не выбран ни один язык — ученики увидят пустой каталог."));
        Assert.That(catalog.OpenInBrowserCommand.CanExecute(null), Is.False);
        Assert.That(catalog.CopyUrlCommand.CanExecute(null), Is.False);

        catalog.EnableRu = true;
        catalog.ShowBuiltIn = false;
        catalog.ShowCustom = false;
        Assert.That(catalog.IsReady, Is.False);
        Assert.That(catalog.EmptyWarningText, Is.EqualTo("Не выбран ни один источник текстов — ученики увидят пустой каталог."));

        catalog.ShowCustom = true;
        Assert.That(catalog.IsReady, Is.True);
        Assert.That(catalog.SummaryText, Is.EqualTo("Сейчас в каталоге: 1 текст (RU: 1)"));

        catalog.EnableRu = false;
        catalog.EnableEn = true;
        Assert.That(catalog.IsReady, Is.False);
        Assert.That(
            catalog.EmptyWarningText,
            Is.EqualTo("Нет готовых текстов для выбранных языков и источников — ученики увидят пустой каталог."));
    }

    [Test]
    public async Task DeletingFolderWhileCatalogOpen_RefreshesCountsAndReadiness()
    {
        using var host = new EditorTestHost();
        var folderId = Guid.NewGuid();
        host.TypingFolders.Seed(new TypingFolderSummary(folderId, "Класс", DateTimeOffset.UtcNow));
        host.TypingTexts.Seed(new TypingTextDetails(
            Guid.NewGuid(),
            "Готовый",
            TypingLanguage.Ru,
            "Кот сидит на окне.",
            "AAAAAA",
            folderId,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.SelectCatalogCommand.ExecuteAsync(null);
        var catalog = (TypingCatalogSettingsViewModel)workspace.SelectedRightPane!;
        catalog.ShowBuiltIn = false;
        catalog.ShowCustom = true;
        Assert.That(catalog.CustomOptionLabel, Is.EqualTo("Мои тексты (1)"));
        Assert.That(catalog.IsReady, Is.True);

        workspace.ConfirmAsync = (_, _) => Task.FromResult(true);
        await workspace.SelectNodeAsync(workspace.FindFolderNode(folderId));
        await workspace.DeleteSelectedCommand.ExecuteAsync(null);

        Assert.That(catalog.CustomOptionLabel, Is.EqualTo("Мои тексты (пока нет)"));
        Assert.That(catalog.IsReady, Is.False);
        Assert.That(catalog.SummaryText, Is.EqualTo("Сейчас в каталоге нет доступных текстов."));
    }

    private static TypingTextDetails Details(
        Guid id,
        string title,
        string body,
        TypingLanguage language = TypingLanguage.Ru) =>
        new(id, title, language, body, "AAAAAA", null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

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
