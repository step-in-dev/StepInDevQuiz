using StepInDev.Quiz.Application.Typing;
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

        workspace.SelectedNode = workspace.BuiltInNodes
            .OfType<TypingBuiltInTextNodeViewModel>()
            .Single(node => node.Id == "ru-warmup-01");
        await workspace.DuplicateSelectedAsync();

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
        Assert.That(editor.ReadinessTooltip, Is.EqualTo("Текст не должен превышать 4000 символов."));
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
        Assert.That(editor.UnsupportedCharsSummary, Does.Contain("H"));
        Assert.That(editor.UnsupportedCharsSummary, Does.Contain("Уберите их или смените язык текста."));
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
            Does.Contain("Нажмите «Нормализовать для клавиатуры», затем уберите оставшиеся символы или смените язык текста."));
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

        Assert.That(editor.StatsText, Does.Contain("~0 мин"));
    }
}
