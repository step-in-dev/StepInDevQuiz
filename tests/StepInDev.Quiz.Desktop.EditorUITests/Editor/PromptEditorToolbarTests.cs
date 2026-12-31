using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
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
        Assert.That(editor.PromptBox.CaretIndex, Is.EqualTo(21), "Caret follows the selection end");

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

        PickCodeBlockLanguage(editor, "Python");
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
        var (window, editor) = Show(host);
        var question = host.Editor.Questions[0];
        editor.PromptBox.Focus();

        var dialog = OpenTableDialog(window, editor);
        var table = dialog.TableEditor;
        Assert.That(dialog.Title, Is.EqualTo("Новая таблица"));
        Assert.That(table.SubmitButton.Content, Is.EqualTo("Вставить"));
        Click(table.AddColumnButton);
        Click(table.AddRowButton);
        table.RowHeadersCheckBox.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.That(table.HeaderBoxes[0].IsEnabled, Is.False);
        table.RowBoxes[0][0].Text = "Петя";
        table.RowBoxes[0][2].Text = "a | b";
        Click(table.SubmitButton);

        Assert.That(dialog.IsVisible, Is.False);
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
        var (window, editor) = Show(host);
        var question = host.Editor.Questions[0];
        editor.PromptBox.Focus();
        editor.PromptBox.CaretIndex = prompt.IndexOf("| 1", StringComparison.Ordinal) + 2;

        var dialog = OpenTableDialog(window, editor);
        var table = dialog.TableEditor;
        Assert.That(dialog.Title, Is.EqualTo("Редактировать таблицу"));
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
        var preview = editor.PromptPreview!;
        Assert.That(preview.IsVisible, Is.True);
        Assert.That(editor.InlineCodeButton.IsEnabled, Is.False);
        Assert.That(editor.CodeBlockButton.IsEnabled, Is.False);
        Assert.That(editor.TableButton.IsEnabled, Is.False);
        Assert.That(editor.ImageButton.IsEnabled, Is.True);
        var blocks = preview.Blocks.Children;
        Assert.That(blocks, Has.Count.EqualTo(3));
        Assert.That(blocks[1].Classes, Does.Contain("prompt-preview-code"));
        Assert.That(blocks[2].Classes, Does.Contain("prompt-preview-table"));

        host.Editor.UndoCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var paragraph = (TextBlock)preview.Blocks.Children.Single();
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
        var (window, _) = TableDialogHarness.ShowQuizEditor(host);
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
        var (window, _) = TableDialogHarness.ShowQuizEditor(host);
        var choice = host.Editor.Questions[0].Choices[0];
        var box = window.GetVisualDescendants().OfType<TextBox>()
            .First(candidate => ReferenceEquals(candidate.DataContext, choice));

        var menu = box.ContextFlyout as MenuFlyout;

        Assert.That(menu, Is.Not.Null);
        Assert.That(
            menu!.Items.OfType<MenuItem>().Select(static item => item.Header as string),
            Is.EqualTo(ContextMenuHeaders));
    }

    [AvaloniaTest]
    public void TableButton_WithSelection_InsertsTableAfterItInsteadOfReplacingIt()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: "Найдите x."));
        var (window, editor) = Show(host);
        var question = host.Editor.Questions[0];
        editor.PromptBox.Focus();
        editor.PromptBox.SelectionStart = 8;
        editor.PromptBox.SelectionEnd = 9;

        Click(OpenTableDialog(window, editor).TableEditor.SubmitButton);

        Assert.That(
            question.Prompt,
            Is.EqualTo("Найдите x\n| Столбец 1 | Столбец 2 |\n| --- | --- |\n|  |  |\n|  |  |\n\n."));
    }

    [AvaloniaTest]
    public void TableButton_CaretInCodeBlockBeforePipeProse_KeepsProseOutOfTable()
    {
        const string prompt = "```\nx = 1\n```\nНайдите A | B";
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: prompt));
        var (window, editor) = Show(host);
        editor.PromptBox.Focus();
        editor.PromptBox.CaretIndex = 5;

        Click(OpenTableDialog(window, editor).TableEditor.SubmitButton);

        Assert.That(
            host.Editor.Questions[0].Prompt,
            Is.EqualTo("```\nx = 1\n```\n| Столбец 1 | Столбец 2 |\n| --- | --- |\n|  |  |\n|  |  |\n\nНайдите A | B"));
    }

    [AvaloniaTest]
    public void CodeBlockMenu_PreviewTurnedOnBeforeDeferredEdit_LeavesPromptUnchanged()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: "Дано:"));
        var (_, editor) = Show(host);
        editor.PromptBox.Focus();
        editor.PromptBox.CaretIndex = 5;

        PickCodeBlockLanguage(editor, "Python");
        editor.PreviewToggleButton.IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Дано:"));
    }

    [AvaloniaTest]
    public void TableButton_SelectionFromProseIntoTable_EditsThatTableInsteadOfSplittingIt()
    {
        const string prompt = "Дано:\n| A | B |\n| --- | --- |\n| 1 | 2 |";
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: prompt));
        var (window, editor) = Show(host);
        editor.PromptBox.Focus();
        editor.PromptBox.SelectionStart = 2;
        editor.PromptBox.SelectionEnd = prompt.IndexOf("| 1", StringComparison.Ordinal) + 2;

        var dialog = OpenTableDialog(window, editor);
        Assert.That(dialog.Title, Is.EqualTo("Редактировать таблицу"));
        Click(dialog.TableEditor.SubmitButton);

        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo(prompt));
    }

    [AvaloniaTest]
    public void TableEditor_AlignmentCycleAndRowRemoval_AreSerialized()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));
        var (window, editor) = Show(host);
        editor.PromptBox.Focus();
        var table = OpenTableDialog(window, editor).TableEditor;

        Click(CellsGridButton(table, row: 0, column: 0));
        Click(CellsGridButton(table, row: 0, column: 1));
        Click(CellsGridButton(table, row: 0, column: 1));
        Click(CellsGridButton(table, row: 2, column: 2));
        Click(table.SubmitButton);

        Assert.That(
            host.Editor.Questions[0].Prompt,
            Is.EqualTo("| Столбец 1 | Столбец 2 |\n| :---: | ---: |\n|  |  |"));
    }

    [AvaloniaTest]
    public void TableEditor_CtrlEnter_SubmitsTable()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));
        var dialog = PressInOpenTableEditor(host, Key.Enter, KeyModifiers.Control);

        Assert.That(dialog.IsVisible, Is.False);
        Assert.That(
            host.Editor.Questions[0].Prompt,
            Is.EqualTo("| Столбец 1 | Столбец 2 |\n| --- | --- |\n|  |  |\n|  |  |"));
    }

    [AvaloniaTest]
    public void TableEditor_Escape_ClosesWithoutChangingPrompt()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: "Дано:"));
        var dialog = PressInOpenTableEditor(host, Key.Escape, KeyModifiers.None);

        Assert.That(dialog.IsVisible, Is.False);
        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Дано:"));
    }

    [AvaloniaTest]
    public void Preview_SingleLineCodeBlock_HasNoLineNumbers()
    {
        Assert.That(CodeBlockTextBlockCount("```python\nprint(1)\n```"), Is.EqualTo(1), "One code line, no gutter");
        Assert.That(CodeBlockTextBlockCount("```python\nx = 1\nprint(x)\n```"), Is.EqualTo(4), "Two code lines plus two line numbers");
    }

    [AvaloniaTest]
    public void InlineCodeButton_PromptNeverFocused_InsertsAtEnd()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: "Выведите "));
        var (_, editor) = Show(host);

        Click(editor.InlineCodeButton);

        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Выведите `код`"));
    }

    [AvaloniaTest]
    public void TableEditor_RowHeadersOnThenOff_KeepsCustomFirstHeader()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));
        var (window, editor) = Show(host);
        editor.PromptBox.Focus();
        var table = OpenTableDialog(window, editor).TableEditor;
        table.HeaderBoxes[0].Text = "Имя";

        table.RowHeadersCheckBox.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        table.RowHeadersCheckBox.IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        Assert.That(table.HeaderBoxes[0].Text, Is.EqualTo("Имя"));
    }

    [AvaloniaTest]
    public void TableEditor_RemoveRowHeaderColumn_KeepsNextColumnHeader()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));
        var (window, editor) = Show(host);
        editor.PromptBox.Focus();
        var table = OpenTableDialog(window, editor).TableEditor;
        Click(table.AddColumnButton);
        table.HeaderBoxes[1].Text = "Возраст";
        table.RowHeadersCheckBox.IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        table.RemoveColumn(0);
        Dispatcher.UIThread.RunJobs();
        Click(table.SubmitButton);

        Assert.That(table.RowHeadersCheckBox.IsChecked, Is.False);
        Assert.That(
            host.Editor.Questions[0].Prompt,
            Does.StartWith("| Возраст | Столбец 3 |\n"));
    }

    [AvaloniaTest]
    public void ContextMenu_IsSharedAndActsOnTheBoxItWasOpenedFor()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var (window, _) = TableDialogHarness.ShowQuizEditor(host);
        var choices = host.Editor.Questions[0].Choices;
        choices[1].Text = "y = 2";
        Dispatcher.UIThread.RunJobs();
        var box = window.GetVisualDescendants().OfType<TextBox>()
            .Single(candidate => ReferenceEquals(candidate.DataContext, choices[1]) && candidate.Text == "y = 2");
        var firstBox = window.GetVisualDescendants().OfType<TextBox>()
            .First(candidate => ReferenceEquals(candidate.DataContext, choices[0]));
        box.Focus();
        box.SelectAll();

        var menu = (MenuFlyout)box.ContextFlyout!;
        Assert.That(firstBox.ContextFlyout, Is.SameAs(menu));
        menu.ShowAt(box);
        Dispatcher.UIThread.RunJobs();
        menu.Items.OfType<MenuItem>().Single(item => (string?)item.Header == "Код в строке")
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        menu.Hide();

        Assert.That(choices[1].Text, Is.EqualTo("`y = 2`"));
    }

    [AvaloniaTest]
    public void PromptPreview_IsCreatedLazilyOnFirstToggle()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: "Дано: `x`"));
        var (window, editor) = Show(host);
        Assert.That(editor.PromptPreview, Is.Null);

        var content = window.Content;
        window.Content = null;
        Dispatcher.UIThread.RunJobs();
        window.Content = content;
        editor.PreviewToggleButton.IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        Assert.That(editor.PromptPreview, Is.Null, "Re-attaching or unchecking must not build the preview");

        editor.PreviewToggleButton.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.That(editor.PromptPreview, Is.Not.Null);
        Assert.That(editor.PromptPreview!.IsVisible, Is.True);
        Assert.That(editor.PromptPreview.Blocks.Children, Has.Count.EqualTo(1));
    }

    [AvaloniaTest]
    public void CodeBlockMenu_IsSharedAcrossCardsAndActsOnOpenedCard()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(2));
        var window = TableDialogHarness.ShowQuizEditor(host).Window;
        var editors = window.GetVisualDescendants().OfType<PromptEditorControl>().ToList();
        Assert.That(editors, Has.Count.EqualTo(2));
        Assert.That(editors.Select(static editor => editor.CodeBlockButton.Flyout), Is.All.Null);

        PickCodeBlockLanguage(editors[1], "Python");
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Question 1"));
        Assert.That(host.Editor.Questions[1].Prompt, Is.EqualTo("Question 2\n```python\nкод\n```"));
    }

    [AvaloniaTest]
    public void CodeBlockButton_SecondClick_ClosesMenuWithoutInserting()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: "Дано:"));
        var (_, editor) = Show(host);
        var menu = PromptCodeBlockMenu.Shared;
        try
        {
            Click(editor.CodeBlockButton);
            Assert.That(menu.IsOpen, Is.True);

            Click(editor.CodeBlockButton);
            Assert.That(menu.IsOpen, Is.False);
            Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Дано:"));
        }
        finally
        {
            menu.Hide();
        }
    }

    [AvaloniaTest]
    public void PromptEditorFrame_RendersStrokeOverlayAboveClippedContent()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: "Дано:"));
        var (_, editor) = TableDialogHarness.ShowQuizEditor(host);

        var frame = editor.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("prompt-editor-frame"));
        var content = editor.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("prompt-editor-content"));
        var stroke = editor.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("prompt-editor-stroke"));
        var layers = ((Panel)frame.Child!).Children;
        var idleBrush = stroke.BorderBrush;

        editor.PromptBox.Focus();
        Dispatcher.UIThread.RunJobs();

        Assert.That(frame.BorderThickness, Is.EqualTo(new Thickness(0)));
        Assert.That(frame.ClipToBounds, Is.False);
        Assert.That(content.ClipToBounds, Is.True);
        Assert.That(content.CornerRadius, Is.EqualTo(stroke.CornerRadius));
        Assert.That(stroke.IsHitTestVisible, Is.False);
        Assert.That(stroke.BorderThickness, Is.EqualTo(new Thickness(1)));
        Assert.That(stroke.BorderBrush, Is.Not.SameAs(idleBrush));
        Assert.That(layers.IndexOf(stroke), Is.GreaterThan(layers.IndexOf(content)));
    }

    [AvaloniaTest]
    public void CodeBlockButton_SecondMouseClick_ClosesMenu()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: "Дано:"));
        var (window, editor) = Show(host);
        var menu = PromptCodeBlockMenu.Shared;
        var center = editor.CodeBlockButton.TranslatePoint(
            new Point(editor.CodeBlockButton.Bounds.Width / 2, editor.CodeBlockButton.Bounds.Height / 2),
            window)!.Value;
        try
        {
            MouseClick(window, center);
            Assert.That(menu.IsOpen, Is.True);

            MouseClick(window, center);
            Assert.That(menu.IsOpen, Is.False, "Clicking the button again must close the menu, not reopen it");
        }
        finally
        {
            menu.Hide();
        }
    }

    private static void MouseClick(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void PickCodeBlockLanguage(PromptEditorControl editor, string header)
    {
        Click(editor.CodeBlockButton);
        var menu = PromptCodeBlockMenu.Shared;
        try
        {
            Assert.That(menu.IsOpen, Is.True);
            Assert.That(menu.Target, Is.SameAs(editor.CodeBlockButton));
            menu.Items.OfType<MenuItem>().Single(item => (string?)item.Header == header)
                .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        finally
        {
            menu.Hide();
        }
    }

    private static (Window Window, PromptEditorControl Editor) Show(EditorTestHost host) =>
        TableDialogHarness.ShowEditor(host);

    private static TableEditorWindow OpenTableDialog(Window owner, PromptEditorControl editor) =>
        TableDialogHarness.OpenTableDialog(owner, editor);

    private static TableEditorWindow PressInOpenTableEditor(EditorTestHost host, Key key, KeyModifiers modifiers)
    {
        var (window, editor) = Show(host);
        editor.PromptBox.Focus();
        var dialog = OpenTableDialog(window, editor);
        dialog.TableEditor.RowBoxes[0][0].RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = modifiers,
        });
        Dispatcher.UIThread.RunJobs();
        return dialog;
    }

    private static int CodeBlockTextBlockCount(string prompt)
    {
        var preview = new PromptPreviewControl();
        var window = new Window { Width = 600, Height = 400, Content = preview };
        window.Show();
        preview.Update(prompt);
        Dispatcher.UIThread.RunJobs();
        return preview.Blocks.Children.Single().GetVisualDescendants().OfType<TextBlock>().Count();
    }

    private static Button CellsGridButton(TableEditorControl table, int row, int column)
    {
        var cell = table.CellsGrid.Children.Single(child => Grid.GetRow(child) == row && Grid.GetColumn(child) == column);
        return cell as Button ?? ((Panel)cell).Children.OfType<Button>().First();
    }

    private static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }
}
