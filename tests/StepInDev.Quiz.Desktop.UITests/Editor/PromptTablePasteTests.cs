using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class PromptTablePasteTests
{
    [AvaloniaTest]
    public void PasteTsv_IntoPromptBox_ConvertsToMarkdownTable()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));
        var prompt = ShowPromptBox(host);
        var question = host.Editor.Questions[0];

        SetClipboardText(prompt, "A\tB\n1\t2");
        prompt.Focus();
        prompt.CaretIndex = 0;
        prompt.Paste();
        UiPump.Until(
            () => question.Prompt.Contains("| --- |", StringComparison.Ordinal),
            TimeSpan.FromSeconds(2));

        Assert.That(question.Prompt, Is.EqualTo("| A | B |\n| --- | --- |\n| 1 | 2 |\n"));
        Assert.That(prompt.Text, Is.EqualTo(question.Prompt));
        Assert.That(prompt.CaretIndex, Is.EqualTo(prompt.Text?.Length ?? 0));
    }

    [AvaloniaTest]
    public void PasteTsv_AfterProseOnSameLine_InsertsLeadingNewline()
    {
        const string lead = "Дана таблица:";
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: lead));
        var prompt = ShowPromptBox(host);
        var question = host.Editor.Questions[0];

        SetClipboardText(prompt, "A\tB\n1\t2");
        prompt.Focus();
        prompt.CaretIndex = lead.Length;
        prompt.SelectionStart = prompt.CaretIndex;
        prompt.SelectionEnd = prompt.CaretIndex;
        prompt.Paste();
        UiPump.Until(
            () => question.Prompt.Contains("| --- |", StringComparison.Ordinal),
            TimeSpan.FromSeconds(2));

        Assert.That(question.Prompt, Is.EqualTo(lead + "\n| A | B |\n| --- | --- |\n| 1 | 2 |\n"));
        Assert.That(prompt.Text, Is.EqualTo(question.Prompt));
    }

    [AvaloniaTest]
    public void PasteTsv_BeforeTrailingProse_InsertsSurroundingNewlines()
    {
        const string lead = "Дана таблица:";
        const string trail = "Какое значение у A | B?";
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: lead + trail));
        var prompt = ShowPromptBox(host);
        var question = host.Editor.Questions[0];

        SetClipboardText(prompt, "A\tB\n1\t2");
        prompt.Focus();
        prompt.CaretIndex = lead.Length;
        prompt.SelectionStart = prompt.CaretIndex;
        prompt.SelectionEnd = prompt.CaretIndex;
        prompt.Paste();
        UiPump.Until(
            () => question.Prompt.Contains("| --- |", StringComparison.Ordinal),
            TimeSpan.FromSeconds(2));

        Assert.That(
            question.Prompt,
            Is.EqualTo(lead + "\n| A | B |\n| --- | --- |\n| 1 | 2 |\n\n" + trail));
        Assert.That(prompt.Text, Is.EqualTo(question.Prompt));
    }

    [AvaloniaTest]
    public void PasteTsv_InsideOpenCodeFence_LeavesTextUntouched()
    {
        const string source = "```python\n\n```";
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: source));
        var prompt = ShowPromptBox(host);
        var question = host.Editor.Questions[0];
        const string tsv = "A\tB\n1\t2";

        SetClipboardText(prompt, tsv);
        prompt.Focus();
        prompt.CaretIndex = "```python\n".Length;
        prompt.SelectionStart = prompt.CaretIndex;
        prompt.SelectionEnd = prompt.CaretIndex;
        prompt.Paste();
        UiPump.Until(
            () => question.Prompt.Contains('A'),
            TimeSpan.FromSeconds(2));

        Assert.That(question.Prompt, Does.Contain("A\tB"));
        Assert.That(question.Prompt, Does.Not.Contain("| --- |"));
        Assert.That(question.Prompt, Does.StartWith("```python"));
        Assert.That(question.Prompt, Does.EndWith("```"));
    }

    [AvaloniaTest]
    public void PastePlainProse_IntoPromptBox_StaysUntouched()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));
        var prompt = ShowPromptBox(host);
        var question = host.Editor.Questions[0];

        SetClipboardText(prompt, "просто текст без таблицы");
        prompt.Focus();
        prompt.CaretIndex = 0;
        prompt.Paste();
        UiPump.Until(
            () => question.Prompt.Contains("просто текст", StringComparison.Ordinal),
            TimeSpan.FromSeconds(2));

        Assert.That(question.Prompt, Is.EqualTo("просто текст без таблицы"));
        Assert.That(question.Prompt, Does.Not.Contain("| --- |"));
    }

    private static TextBox ShowPromptBox(EditorTestHost host)
    {
        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var prompt = editor.GetVisualDescendants()
            .OfType<TextBox>()
            .FirstOrDefault(box => box.Name == "PromptBox");
        Assert.That(prompt, Is.Not.Null, "PromptBox should be materialized after Show()");
        return prompt!;
    }

    private static void SetClipboardText(TextBox prompt, string text)
    {
        var clipboard = TopLevel.GetTopLevel(prompt)?.Clipboard;
        Assert.That(clipboard, Is.Not.Null, "Window clipboard should be available");
        clipboard!.SetTextAsync(text).GetAwaiter().GetResult();
        Dispatcher.UIThread.RunJobs();
    }
}
