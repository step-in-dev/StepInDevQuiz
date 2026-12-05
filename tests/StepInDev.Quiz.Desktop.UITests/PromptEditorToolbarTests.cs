using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class PromptEditorToolbarTests
{
    private static readonly string[] ExistingHeaders = ["A", "B"];
    private static readonly string[] ContextMenuHeaders = ["Вырезать", "Копировать", "Вставить", "Код в строке", "Блок кода"];

    [SetUp]
    public void ResetSessionLanguage() => TextBoxFormatting.LastCodeLanguage = null;

    [AvaloniaTest]
    public void InlineCodeButton_KeepsSelectionAcrossFocusChange_WrapsThenUnwraps()
    {
        const string prompt = "Что выведет print(x)?";
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: prompt));
        var (_, editor) = Show(host);
        var question = host.Editor.Questions[0];
        editor.PromptBox.Focus();
        editor.PromptBox.SelectionStart = 12;
        editor.PromptBox.SelectionEnd = 20;

        editor.InlineCodeButton.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.That(editor.PromptBox.SelectedText, Is.EqualTo("print(x)"), "Toolbar focus must not clear the selection");

        Click(editor.InlineCodeButton);
        Assert.That(question.Prompt, Is.EqualTo("Что выведет `print(x)`?"));
        Assert.That(editor.PromptBox.SelectedText, Is.EqualTo("print(x)"));

        Click(editor.InlineCodeButton);
        Assert.That(question.Prompt, Is.EqualTo(prompt));
    }

    [AvaloniaTest]
    public void CodeBlockMenu_Python_InsertsTaggedFenceAndRemembersLanguage()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: "Дано:"));
        var (_, editor) = Show(host);
        var question = host.Editor.Questions[0];
        editor.PromptBox.Focus();
        editor.PromptBox.CaretIndex = 5;

        var python = ((MenuFlyout)editor.CodeBlockButton.Flyout!).Items.OfType<MenuItem>()
            .Single(item => (string?)item.Header == "Python");
        python.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.That(question.Prompt, Is.EqualTo("Дано:\n```python\nкод\n```"));
        Assert.That(editor.PromptBox.SelectedText, Is.EqualTo("код"));
        Assert.That(TextBoxFormatting.LastCodeLanguage, Is.EqualTo("python"));
    }

    [AvaloniaTest]
    public void CtrlShiftE_BeforeAnyLanguageChoice_InsertsPlainFence()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));
        var (window, editor) = Show(host);
        editor.PromptBox.Focus();

        window.KeyPressQwerty(PhysicalKey.E, RawInputModifiers.Control | RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("```\nкод\n```"));
    }

    [AvaloniaTest]
    public void TableButton_EmptyPrompt_InsertsEditedTableAsOneUndoStep()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));
        var (_, editor) = Show(host);
        var question = host.Editor.Questions[0];
        editor.PromptBox.Focus();

        Click(editor.TableButton);
        var table = editor.TableEditor;
        Assert.That(table.TitleText.Text, Is.EqualTo("Новая таблица"));
        Assert.That(table.SubmitButton.Content, Is.EqualTo("Вставить"));
        Click(table.AddColumnButton);
        Click(table.AddRowButton);
        table.RowHeadersCheckBox.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.That(table.HeaderBoxes[0].IsEnabled, Is.False);
        table.RowBoxes[0][0].Text = "Петя";
        table.RowBoxes[0][2].Text = "a | b";
        Click(table.SubmitButton);

        Assert.That(
            question.Prompt,
            Is.EqualTo("|  | Столбец 2 | Столбец 3 |\n| --- | --- | --- |\n| Петя |  | a \\| b |\n|  |  |  |\n|  |  |  |"));
        Assert.That(editor.PromptBox.Text, Is.EqualTo(question.Prompt));

        host.Editor.UndoCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.That(question.Prompt, Is.Empty);
    }

    [AvaloniaTest]
    public void TableButton_CaretInsideTable_EditsThatTableInPlace()
    {
        const string prompt = "Дано:\n| A | B |\n| --- | ---: |\n| 1 | 2 |\nНайдите сумму.";
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: prompt));
        var (_, editor) = Show(host);
        var question = host.Editor.Questions[0];
        editor.PromptBox.Focus();
        editor.PromptBox.CaretIndex = prompt.IndexOf("| 1", StringComparison.Ordinal) + 2;

        Click(editor.TableButton);
        var table = editor.TableEditor;
        Assert.That(table.TitleText.Text, Is.EqualTo("Редактировать таблицу"));
        Assert.That(table.HeaderBoxes.Select(static box => box.Text), Is.EqualTo(ExistingHeaders));
        Assert.That(table.RowBoxes[0][1].Text, Is.EqualTo("2"));
        table.RowBoxes[0][1].Text = "3";
        Click(table.SubmitButton);

        Assert.That(question.Prompt, Is.EqualTo("Дано:\n| A | B |\n| --- | ---: |\n| 1 | 3 |\nНайдите сумму."));
    }

    [AvaloniaTest]
    public void PreviewToggle_SwapsEditorForRenderedPrompt_AndFollowsUndo()
    {
        const string prompt = "Что выведет `f(2)`?\n```python\ndef f(x):\n    return x * 2\n```\n| A | B |\n| --- | --- |\n| 1 | 2 |";
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: "Старый текст"));
        var (_, editor) = Show(host);
        var question = host.Editor.Questions[0];
        question.Prompt = prompt;
        host.Editor.FlushPendingHistoryCheckpoint();

        editor.PreviewToggleButton.IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Assert.That(editor.PromptBox.IsVisible, Is.False);
        Assert.That(editor.PromptPreview.IsVisible, Is.True);
        Assert.That(editor.InlineCodeButton.IsEnabled, Is.False);
        Assert.That(editor.CodeBlockButton.IsEnabled, Is.False);
        Assert.That(editor.TableButton.IsEnabled, Is.False);
        Assert.That(editor.ImageButton.IsEnabled, Is.True);
        var blocks = editor.PromptPreview.Blocks.Children;
        Assert.That(blocks, Has.Count.EqualTo(3));
        Assert.That(blocks[1].Classes, Does.Contain("prompt-preview-code"));
        Assert.That(blocks[2].Classes, Does.Contain("prompt-preview-table"));

        host.Editor.UndoCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var paragraph = (TextBlock)editor.PromptPreview.Blocks.Children.Single();
        Assert.That(paragraph.Inlines!.OfType<Avalonia.Controls.Documents.Run>().Single().Text, Is.EqualTo("Старый текст"));

        editor.PreviewToggleButton.IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        Assert.That(editor.PromptBox.IsVisible, Is.True);
        Assert.That(editor.InlineCodeButton.IsEnabled, Is.True);
    }

    [AvaloniaTest]
    public void CtrlE_InChoiceTextBox_WrapsSelectionInBackticks()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var (window, _) = Show(host);
        var choice = host.Editor.Questions[0].Choices[0];
        choice.Text = "x = 1";
        Dispatcher.UIThread.RunJobs();
        var box = window.GetVisualDescendants().OfType<TextBox>()
            .Single(candidate => ReferenceEquals(candidate.DataContext, choice) && candidate.Text == "x = 1");
        box.Focus();
        box.SelectAll();

        window.KeyPressQwerty(PhysicalKey.E, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();

        Assert.That(choice.Text, Is.EqualTo("`x = 1`"));
    }

    [AvaloniaTest]
    public void ChoiceTextBox_ContextMenu_OffersCodeFormatting()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var (window, _) = Show(host);
        var choice = host.Editor.Questions[0].Choices[0];
        var box = window.GetVisualDescendants().OfType<TextBox>()
            .First(candidate => ReferenceEquals(candidate.DataContext, choice));

        var menu = box.ContextFlyout as MenuFlyout;

        Assert.That(menu, Is.Not.Null);
        Assert.That(
            menu!.Items.OfType<MenuItem>().Select(static item => item.Header as string),
            Is.EqualTo(ContextMenuHeaders));
    }

    private static (Window Window, PromptEditorControl Editor) Show(EditorTestHost host)
    {
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = new QuizEditorView { DataContext = host.Editor },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var editor = window.GetVisualDescendants().OfType<PromptEditorControl>().First();
        return (window, editor);
    }

    private static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }
}
