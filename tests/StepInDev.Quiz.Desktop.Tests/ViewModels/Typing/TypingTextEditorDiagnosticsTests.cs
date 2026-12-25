using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TypingTextEditorDiagnosticsTests
{
    [Test]
    public void SwitchToSuggestedLanguage_SwitchesAndClearsBanner()
    {
        using var host = new EditorTestHost();
        var editor = new TypingTextEditorViewModel(
            host.Shell,
            host.Shell.TypingWorkspace,
            Details("English", TypingLanguage.Ru, "Hello, world!!!!"));

        Assert.That(editor.SuggestedLanguage, Is.EqualTo(TypingLanguage.En));
        Assert.That(editor.SwitchLanguageLabel, Is.EqualTo("Переключить на EN"));

        editor.SwitchToSuggestedLanguageCommand.Execute(null);

        Assert.That(editor.Language, Is.EqualTo(TypingLanguage.En));
        Assert.That(editor.IsReady, Is.True);
        Assert.That(editor.HasUnsupportedChars, Is.False);
        Assert.That(editor.HasSuggestedLanguage, Is.False);
    }

    [Test]
    public void FindNextOffLayout_AdvancesAndWrapsViaDelegates()
    {
        using var host = new EditorTestHost();
        var body = "Привет e мир @ тут e.";
        var editor = new TypingTextEditorViewModel(
            host.Shell,
            host.Shell.TypingWorkspace,
            Details("Опечатки", TypingLanguage.Ru, body));
        var caret = 0;
        var selections = new List<(int Start, int Length)>();
        editor.GetBodyCaretIndex = () => caret;
        editor.SelectBodyRange = (start, length) =>
        {
            selections.Add((start, length));
            caret = start + length;
        };

        Assert.That(editor.CanFindNextOffLayout, Is.True);
        editor.FindNextOffLayoutCommand.Execute(null);
        editor.FindNextOffLayoutCommand.Execute(null);
        editor.FindNextOffLayoutCommand.Execute(null);
        editor.FindNextOffLayoutCommand.Execute(null);

        Assert.That(
            selections,
            Is.EqualTo(
            [
                (body.IndexOf('e'), 1),
                (body.IndexOf('@'), 1),
                (body.LastIndexOf('e'), 1),
                (body.IndexOf('e'), 1)
            ]));
    }

    [Test]
    public void UndoNormalize_RestoresBodyAndClearsOnManualEdit()
    {
        using var host = new EditorTestHost();
        var original = "«Кот» — сидит\nна окне.";
        var editor = new TypingTextEditorViewModel(
            host.Shell,
            host.Shell.TypingWorkspace,
            Details("Кавычки", TypingLanguage.Ru, original));

        editor.NormalizeForKeyboardCommand.Execute(null);
        Assert.That(editor.Body, Is.EqualTo("\"Кот\" - сидит на окне."));
        Assert.That(editor.CanUndoNormalize, Is.True);

        editor.UndoNormalizeCommand.Execute(null);
        Assert.That(editor.Body, Is.EqualTo(original));
        Assert.That(editor.CanUndoNormalize, Is.False);

        editor.NormalizeForKeyboardCommand.Execute(null);
        Assert.That(editor.CanUndoNormalize, Is.True);
        editor.Body += "!";
        Assert.That(editor.CanUndoNormalize, Is.False);
    }

    [Test]
    public async Task OverLimitWithExtraSpaces_AllowsNormalizeToRecoverAutosave()
    {
        using var host = new EditorTestHost();
        var details = Details("Длинный", TypingLanguage.Ru, "Кот сидит на окне.");
        host.TypingTexts.Seed(details);
        var editor = new TypingTextEditorViewModel(host.Shell, host.Shell.TypingWorkspace, details);

        editor.Body = new string('а', TypingLimits.MaxBodyLength) + "   ";

        Assert.That(editor.IsIntegrityError, Is.True);
        Assert.That(editor.CanNormalizeForKeyboard, Is.True);
        Assert.That(
            editor.UnsupportedCharsSummary,
            Does.Contain("Можно убрать лишние пробелы и переносы, нажав «Подготовить для клавиатуры»."));
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));

        editor.NormalizeForKeyboardCommand.Execute(null);
        await editor.SaveQuietAsync();

        Assert.That(editor.IsIntegrityError, Is.False);
        Assert.That(editor.IsBodyOverLimit, Is.False);
        Assert.That(editor.IsReady, Is.True);
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Saved));
    }

    [TestCase(0, "0 слов")]
    [TestCase(1, "1 слово")]
    [TestCase(2, "2 слова")]
    [TestCase(5, "5 слов")]
    [TestCase(21, "21 слово")]
    public void StatsText_UsesRussianWordPluralization(int words, string expected)
    {
        using var host = new EditorTestHost();
        var body = string.Join(' ', Enumerable.Repeat("кот", words));
        var editor = new TypingTextEditorViewModel(
            host.Shell,
            host.Shell.TypingWorkspace,
            Details("Счёт", TypingLanguage.Ru, body));

        Assert.That(editor.StatsText, Does.Contain($"· {expected} ·"));
    }

    [Test]
    public void FindNextOffLayout_SelectsFullEmojiSurrogatePair()
    {
        using var host = new EditorTestHost();
        var body = "Привет 😀 мир!";
        var editor = new TypingTextEditorViewModel(
            host.Shell,
            host.Shell.TypingWorkspace,
            Details("Эмодзи", TypingLanguage.Ru, body));
        var selections = new List<(int Start, int Length)>();
        editor.GetBodyCaretIndex = () => 0;
        editor.SelectBodyRange = (start, length) => selections.Add((start, length));

        editor.FindNextOffLayoutCommand.Execute(null);

        Assert.That(selections, Is.EqualTo([(body.IndexOf("😀", StringComparison.Ordinal), 2)]));
    }

    [Test]
    public void SuggestedLanguage_HidesNormalizeAndFindNextUntilSwitched()
    {
        using var host = new EditorTestHost();
        var body = "“Don’t worry!”\nHello, world!";
        var editor = new TypingTextEditorViewModel(
            host.Shell,
            host.Shell.TypingWorkspace,
            Details("English", TypingLanguage.Ru, body));

        Assert.That(editor.HasSuggestedLanguage, Is.True);
        Assert.That(editor.SuggestedLanguage, Is.EqualTo(TypingLanguage.En));
        Assert.That(editor.CanNormalizeForKeyboard, Is.False);
        Assert.That(editor.CanFindNextOffLayout, Is.False);

        editor.SwitchToSuggestedLanguageCommand.Execute(null);

        Assert.That(editor.HasSuggestedLanguage, Is.False);
        Assert.That(editor.CanNormalizeForKeyboard, Is.True);
        editor.NormalizeForKeyboardCommand.Execute(null);
        Assert.That(editor.Body, Is.EqualTo("\"Don't worry!\" Hello, world!"));
        Assert.That(editor.IsReady, Is.True);
    }

    [Test]
    public async Task SyncEditorRow_UpdatesTreeNodeIsNotReadyAndToolTip()
    {
        using var host = new EditorTestHost();
        var details = Details("Черновик", TypingLanguage.Ru, "Коротко");
        host.TypingTexts.Seed(details);
        var workspace = host.Shell.TypingWorkspace;
        await workspace.LoadAsync();
        await workspace.OpenCustomAsync(details.Id);
        var node = workspace.FindCustomNode(details.Id)!;
        var editor = (TypingTextEditorViewModel)workspace.SelectedRightPane!;

        Assert.That(node.IsNotReady, Is.True);
        Assert.That(node.ToolTipText, Does.Contain("Не готов к прохождению"));

        editor.Body = "Кот сидит на тёплом окне.";

        Assert.That(node.IsNotReady, Is.False);
        Assert.That(node.ToolTipText, Does.Not.Contain("Не готов к прохождению"));
    }

    private static TypingTextDetails Details(string title, TypingLanguage language, string body) =>
        new(Guid.NewGuid(), title, language, body, "AAAAAA", null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
}
