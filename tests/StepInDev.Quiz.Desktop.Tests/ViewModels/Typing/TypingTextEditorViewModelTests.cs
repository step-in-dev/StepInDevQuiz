using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TypingTextEditorViewModelTests
{
    [Test]
    public async Task BodyChange_AutosavesAndNormalizeClearsWarning()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Черновик",
            TypingLanguage.Ru,
            "«Кот сидит на окне»",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        host.TypingTexts.Seed(details);
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);

        Assert.That(editor.HasUnsupportedChars, Is.True);
        Assert.That(editor.IsReady, Is.False);
        Assert.That(editor.UnsupportedCharsSummary, Does.Contain("«"));

        editor.NormalizeForKeyboardCommand.Execute(null);
        await editor.SaveQuietAsync();

        Assert.That(editor.Body, Is.EqualTo("\"Кот сидит на окне\""));
        Assert.That(editor.HasUnsupportedChars, Is.False);
        Assert.That(editor.IsReady, Is.True);
        Assert.That(host.TypingTexts.UpdateCallCount, Is.GreaterThan(0));
        Assert.That(host.TypingTexts.Items[details.Id].Body, Is.EqualTo("\"Кот сидит на окне\""));
    }

    [Test]
    public async Task BuiltIn_IsReadOnlyAndDuplicateCreatesCustomCopy()
    {
        using var host = new EditorTestHost();
        Assert.That(host.BuiltInTypingTexts.TryGetById("ru-warmup-01", out var builtIn), Is.True);
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        var editor = new TypingTextEditorViewModel(host.Shell, workspace, builtIn);

        Assert.That(editor.IsBuiltIn, Is.True);
        editor.Body = "нельзя менять встроенный текст";
        await editor.SaveQuietAsync();
        Assert.That(host.TypingTexts.UpdateCallCount, Is.EqualTo(0));

        await workspace.SelectBuiltInNodeAsync(workspace.FindBuiltInNode("ru-warmup-01")!);
        await workspace.DuplicateBuiltInCommand.ExecuteAsync(null);

        Assert.That(host.TypingTexts.Items, Has.Count.EqualTo(1));
        Assert.That(host.TypingTexts.Items.Values.Single().Title, Is.EqualTo(builtIn.Title));
        Assert.That(workspace.SelectedRightPane, Is.InstanceOf<TypingTextEditorViewModel>());
        Assert.That(((TypingTextEditorViewModel)workspace.SelectedRightPane!).IsBuiltIn, Is.False);
    }

    [Test]
    public void BodyOverLimit_ShowsRussianLengthMessage()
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
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);

        editor.Body = new string('а', 4001);

        Assert.That(editor.IsReady, Is.False);
        Assert.That(editor.ReadinessIssues, Has.Count.EqualTo(1));
        Assert.That(editor.ReadinessIssues[0], Is.EqualTo("Текст не должен превышать 4000 символов."));
        Assert.That(editor.HasUnsupportedChars, Is.True);
        Assert.That(editor.UnsupportedCharsSummary, Is.EqualTo("Текст не должен превышать 4000 символов."));
        Assert.That(editor.CanNormalizeForKeyboard, Is.False);
    }

    [Test]
    public void LatinLettersInRussianText_ShowNormalizeBanner()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Hello",
            TypingLanguage.Ru,
            "Hello, world!!!!",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);

        Assert.That(editor.IsReady, Is.False);
        Assert.That(editor.HasUnsupportedChars, Is.True);
        Assert.That(editor.CanNormalizeForKeyboard, Is.False);
        Assert.That(editor.SuggestedLanguage, Is.EqualTo(TypingLanguage.En));
        Assert.That(editor.HasSuggestedLanguage, Is.True);
        Assert.That(editor.SwitchLanguageLabel, Is.EqualTo("Переключить на EN"));
        Assert.That(editor.UnsupportedCharsSummary, Does.Contain("английском (EN)"));
        Assert.That(editor.UnsupportedCharsSummary, Does.Not.Contain("H (лат.)"));
        editor.NormalizeForKeyboardCommand.Execute(null);
        Assert.That(editor.Body, Is.EqualTo("Hello, world!!!!"));
    }

    [Test]
    public void MixedTypographicApostrophe_OffersNormalize()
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
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);

        Assert.That(editor.IsReady, Is.False);
        Assert.That(editor.CanNormalizeForKeyboard, Is.True);
        Assert.That(
            editor.UnsupportedCharsSummary,
            Does.Contain("Нажмите «Подготовить для клавиатуры», затем уберите оставшиеся символы или смените язык текста."));
        editor.NormalizeForKeyboardCommand.Execute(null);
        Assert.That(editor.Body, Is.EqualTo("Кот Hello!!!!"));
        Assert.That(editor.CanNormalizeForKeyboard, Is.False);
    }

    [Test]
    public void RussianTypographicApostrophe_NormalizesToReadyText()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Кот",
            TypingLanguage.Ru,
            "Кот’ сидит на окне.",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);

        Assert.That(editor.CanNormalizeForKeyboard, Is.True);
        editor.NormalizeForKeyboardCommand.Execute(null);
        Assert.That(editor.Body, Is.EqualTo("Кот сидит на окне."));
        Assert.That(editor.IsReady, Is.True);
    }

    [Test]
    public void EmptyDraft_ShowsZeroMinutes()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Черновик",
            TypingLanguage.Ru,
            string.Empty,
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);

        Assert.That(editor.StatsText, Does.Contain("~0 мин при 80 зн/мин"));
    }

    [Test]
    public void StatsText_EstimatesMinutesAt80CharsPerMinute()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Текст",
            TypingLanguage.Ru,
            new string('а', 106),
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);

        Assert.That(editor.StatsText, Is.EqualTo("106 зн. · 1 слово · ~2 мин при 80 зн/мин"));
    }

    [Test]
    public void MultipleReadinessIssues_AreListed_AndOpenInBrowserFollowsReady()
    {
        using var host = new EditorTestHost();
        var details = new TypingTextDetails(
            Guid.NewGuid(),
            "Черновик",
            TypingLanguage.Ru,
            "Hi",
            "AAAAAA",
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);

        Assert.That(editor.IsReady, Is.False);
        Assert.That(editor.ReadinessIssues, Has.Count.EqualTo(2));
        Assert.That(editor.ReadinessIssues[0], Is.EqualTo("Текст должен содержать минимум 10 символов."));
        Assert.That(editor.ReadinessIssues[1], Does.Contain("английском (EN)"));
        Assert.That(editor.OpenInBrowserCommand.CanExecute(null), Is.False);
        Assert.That(editor.CopyUrlCommand.CanExecute(null), Is.False);

        editor.Body = "Кот сидит на окне.";

        Assert.That(editor.IsReady, Is.True);
        Assert.That(editor.ReadinessIssues, Is.Empty);
        Assert.That(editor.OpenInBrowserCommand.CanExecute(null), Is.True);
        Assert.That(editor.CopyUrlCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task BodyOverLimit_PausesAutosaveWithoutToastsAndHighlightsCounter()
    {
        using var host = new EditorTestHost();
        var details = SeedDetails(host, "Длинный", "Кот сидит на окне.");
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);

        editor.Body = new string('а', TypingLimits.MaxBodyLength + 120);
        editor.Body = new string('б', TypingLimits.MaxBodyLength + 121);
        await Task.Delay(500);

        Assert.That(editor.IsBodyOverLimit, Is.True);
        Assert.That(editor.StatsText, Does.Contain("4121 / 4000 зн."));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.TypingTexts.UpdateCallCount, Is.EqualTo(0));
        Assert.That(host.Notifier.Errors, Is.Empty);

        editor.Body = "Кот сидит на окне.";
        await editor.SaveQuietAsync();

        Assert.That(editor.IsBodyOverLimit, Is.False);
        Assert.That(editor.StatsText, Does.Not.Contain("/ 4000"));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
        Assert.That(host.TypingTexts.UpdateCallCount, Is.EqualTo(1));
    }

    [Test]
    public async Task BodyOverLimit_SwitchingAwayBlocksNavigationWithSingleToast()
    {
        using var host = new EditorTestHost();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        host.TypingTexts.Seed(Details(firstId, "Первый", "Кот сидит на окне."));
        host.TypingTexts.Seed(Details(secondId, "Второй", "Пёс бежит по двору."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.OpenCustomAsync(firstId);
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = new string('а', TypingLimits.MaxBodyLength + 1);

        await workspace.OpenCustomAsync(secondId);

        Assert.That(workspace.SelectedRightPane, Is.SameAs(editor));
        Assert.That(editor.Id, Is.EqualTo(firstId));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Текст не должен превышать 4000 символов."]));
    }

    [Test]
    public async Task PersistenceFailure_ToastsOnceAcrossRepeatedFailuresAndRecovers()
    {
        using var host = new EditorTestHost();
        var details = SeedDetails(host, "Черновик", "Кот сидит на окне.");
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);
        host.TypingTexts.FailNextUpdateCount = 2;
        host.TypingTexts.UpdateFailureMessage = "Диск недоступен";
        editor.Body = "Кот сидит на окне!";

        await Assert.ThatAsync(
            async () => await editor.SaveQuietAsync(),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        editor.Body = "Кот сидит на окне?";
        await Assert.ThatAsync(
            async () => await editor.SaveQuietAsync(),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        editor.Body = "Кот сидит на окне.";
        await editor.SaveQuietAsync();
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));

        host.TypingTexts.FailNextUpdateCount = 1;
        editor.Body = "Кот сидит на окне снова.";
        await Assert.ThatAsync(
            async () => await editor.SaveQuietAsync(),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен", "Диск недоступен"]));
    }

    [Test]
    public async Task ImportTxt_LongFilename_ClampsTitleToMaxLength()
    {
        using var host = new EditorTestHost();
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        var longName = new string('a', TypingLimits.MaxTitleLength + 15);
        var path = Path.Combine(Path.GetTempPath(), longName + ".txt");
        await File.WriteAllTextAsync(path, "Кот сидит на окне.");
        workspace.PickOpenTxtPathAsync = () => Task.FromResult<string?>(path);

        try
        {
            await workspace.ImportTxtCommand.ExecuteAsync(null);
        }
        finally
        {
            File.Delete(path);
        }

        var created = host.TypingTexts.Items.Values.Single();
        Assert.That(created.Title.Length, Is.LessThanOrEqualTo(TypingLimits.MaxTitleLength));
        Assert.That(created.Body, Is.EqualTo("Кот сидит на окне."));
        Assert.That(host.Notifier.Errors, Is.Empty);
    }

    [Test]
    public async Task BodyOverLimit_DeleteCurrentDraft_DoesNotRequireSave()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Черновик", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.OpenCustomAsync(id);
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = new string('а', TypingLimits.MaxBodyLength + 1);
        workspace.ConfirmAsync = (_, _) => Task.FromResult(true);

        await workspace.DeleteSelectedCommand.ExecuteAsync(null);

        Assert.That(host.TypingTexts.Items.ContainsKey(id), Is.False);
        Assert.That(workspace.SelectedRightPane, Is.Null);
        Assert.That(host.Notifier.Errors, Is.Empty);
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Idle));
        Assert.That(host.Shell.SaveError, Is.Empty);
    }

    [Test]
    public async Task PersistNow_EditDuringSave_DoesNotMarkOverLimitDraftSaved()
    {
        using var host = new EditorTestHost();
        var details = SeedDetails(host, "Черновик", "Кот сидит на окне.");
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);
        editor.Body = "Кот сидит на окне снова.";

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.TypingTexts.BeforeUpdateAsync = async _ =>
        {
            entered.TrySetResult();
            await release.Task;
        };

        var saving = editor.SaveQuietAsync();
        await entered.Task;
        editor.Body = new string('а', TypingLimits.MaxBodyLength + 1);
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
        release.TrySetResult();
        await saving;

        Assert.That(editor.IsBodyOverLimit, Is.True);
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Shell.SaveError, Is.EqualTo("Текст не должен превышать 4000 символов."));
        Assert.That(host.TypingTexts.Items[details.Id].Body, Is.EqualTo("Кот сидит на окне снова."));
    }

    [Test]
    public async Task DeleteCurrentDraft_WhenDeleteFails_KeepsEditorAndLibraryRow()
    {
        using var host = new EditorTestHost();
        var id = Guid.NewGuid();
        host.TypingTexts.Seed(Details(id, "Черновик", "Кот сидит на окне."));
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.OpenCustomAsync(id);
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;
        editor.Body = "Кот сидит на окне снова.";
        workspace.ConfirmAsync = (_, _) => Task.FromResult(true);
        host.TypingTexts.FailNextDeleteCount = 1;

        await workspace.DeleteSelectedCommand.ExecuteAsync(null);

        Assert.That(host.TypingTexts.Items.ContainsKey(id), Is.True);
        Assert.That(workspace.SelectedRightPane, Is.SameAs(editor));
        Assert.That(editor.Body, Is.EqualTo("Кот сидит на окне снова."));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Ошибка удаления текста."]));

        await Task.Delay(400);
        Assert.That(host.TypingTexts.Items[id].Body, Is.EqualTo("Кот сидит на окне снова."));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
    }

    private static TypingTextDetails SeedDetails(EditorTestHost host, string title, string body)
    {
        var details = Details(Guid.NewGuid(), title, body);
        host.TypingTexts.Seed(details);
        return details;
    }

    private static TypingTextDetails Details(Guid id, string title, string body) =>
        new(id, title, TypingLanguage.Ru, body, "AAAAAA", null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
}
