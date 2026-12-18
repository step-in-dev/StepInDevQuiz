using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Views;
using static StepInDev.Quiz.Desktop.UITests.Support.TableDialogHarness;

namespace StepInDev.Quiz.Desktop.UITests;

/// <summary>The table editor as a modal dialog: survives outside clicks and asks before discarding edits.</summary>
[TestFixture]
public sealed class TableEditorDialogTests
{
    private const string Prompt = "Дано:";

    private enum CloseRoute
    {
        Escape,
        CancelButton,
        WindowClose,
    }

    private static readonly CloseRoute[] AllCloseRoutes = Enum.GetValues<CloseRoute>();

    [AvaloniaTest]
    public void ClickOnOwnerWindow_KeepsDialogOpenWithTypedText()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: Prompt));
        var (window, editor) = ShowEditor(host);
        editor.PromptBox.Focus();
        var dialog = OpenTableDialog(window, editor);
        dialog.TableEditor.RowBoxes[0][0].Text = "Петя";

        window.MouseDown(new Point(window.Width - 4, window.Height - 4), MouseButton.Left);
        window.MouseUp(new Point(window.Width - 4, window.Height - 4), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.That(dialog.IsVisible, Is.True);
        Assert.That(dialog.TableEditor.RowBoxes[0][0].Text, Is.EqualTo("Петя"));
        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo(Prompt));
    }

    [AvaloniaTest]
    public void Close_Untouched_ClosesWithoutConfirmation()
    {
        foreach (var route in AllCloseRoutes)
        {
            using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: Prompt));
            var (dialog, confirmations) = OpenWithConfirmAnswer(host, answer: true);

            CloseVia(dialog, route);

            Assert.That(dialog.IsVisible, Is.False, route.ToString());
            Assert.That(confirmations, Is.Empty, route.ToString());
            Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo(Prompt), route.ToString());
        }
    }

    [AvaloniaTest]
    public void Close_Modified_DeclineDiscard_KeepsDialogAndEdits()
    {
        foreach (var route in AllCloseRoutes)
        {
            using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: Prompt));
            var (dialog, confirmations) = OpenWithConfirmAnswer(host, answer: false);
            dialog.TableEditor.RowBoxes[1][1].Text = "42";

            CloseVia(dialog, route);

            Assert.That(confirmations, Has.Count.EqualTo(1), route.ToString());
            Assert.That(confirmations[0], Is.EqualTo("Закрыть редактор таблицы?"));
            Assert.That(dialog.IsVisible, Is.True, route.ToString());
            Assert.That(dialog.TableEditor.RowBoxes[1][1].Text, Is.EqualTo("42"), route.ToString());
        }
    }

    [AvaloniaTest]
    public void Close_Modified_ConfirmDiscard_ClosesAndLeavesPromptUnchanged()
    {
        foreach (var route in AllCloseRoutes)
        {
            using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: Prompt));
            var (dialog, confirmations) = OpenWithConfirmAnswer(host, answer: true);
            dialog.TableEditor.HeaderBoxes[0].Text = "Имя";

            CloseVia(dialog, route);

            Assert.That(confirmations, Has.Count.EqualTo(1), route.ToString());
            Assert.That(dialog.IsVisible, Is.False, route.ToString());
            Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo(Prompt), route.ToString());
        }
    }

    [AvaloniaTest]
    public void Close_Modified_ShowsRealConfirmWindow_NoKeepsDialog_YesClosesIt()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: Prompt));
        var (window, editor) = ShowEditor(host);
        editor.PromptBox.Focus();
        var dialog = OpenTableDialog(window, editor);
        dialog.TableEditor.RowBoxes[0][0].Text = "Петя";

        dialog.Close();
        Dispatcher.UIThread.RunJobs();
        var confirm = dialog.OwnedWindows.OfType<ConfirmWindow>().Single();
        Assert.That(confirm.Message, Is.EqualTo("Внесённые изменения не будут сохранены. Закрыть без сохранения?"));
        Click(ConfirmButton(confirm, "Нет"));

        Assert.That(confirm.IsVisible, Is.False);
        Assert.That(dialog.IsVisible, Is.True);
        Assert.That(dialog.TableEditor.RowBoxes[0][0].Text, Is.EqualTo("Петя"));

        dialog.Close();
        Dispatcher.UIThread.RunJobs();
        Click(ConfirmButton(dialog.OwnedWindows.OfType<ConfirmWindow>().Single(confirmWindow => confirmWindow.IsVisible), "Да"));

        Assert.That(dialog.IsVisible, Is.False);
        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo(Prompt));
    }

    [AvaloniaTest]
    public void Close_EditRevertedOrWhitespaceOnly_ClosesWithoutConfirmation()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: Prompt));
        var (dialog, confirmations) = OpenWithConfirmAnswer(host, answer: false);
        var header = dialog.TableEditor.HeaderBoxes[0];
        header.Text = "Имя";
        header.Text = "Столбец 1";
        dialog.TableEditor.RowBoxes[0][0].Text = "  ";

        dialog.Close();
        Dispatcher.UIThread.RunJobs();

        Assert.That(confirmations, Is.Empty);
        Assert.That(dialog.IsVisible, Is.False);
    }

    [AvaloniaTest]
    public void Submit_Modified_SkipsConfirmationAndWritesTable()
    {
        foreach (var useKeyboard in new[] { true, false })
        {
            using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));
            var (dialog, confirmations) = OpenWithConfirmAnswer(host, answer: false);
            var cell = dialog.TableEditor.RowBoxes[0][0];
            cell.Text = "Петя";

            if (useKeyboard)
            {
                cell.Focus();
                Press(dialog, PhysicalKey.Enter, RawInputModifiers.Control);
            }
            else
            {
                Click(dialog.TableEditor.SubmitButton);
            }

            Assert.That(confirmations, Is.Empty, $"keyboard: {useKeyboard}");
            Assert.That(dialog.IsVisible, Is.False, $"keyboard: {useKeyboard}");
            Assert.That(
                host.Editor.Questions[0].Prompt,
                Is.EqualTo("| Столбец 1 | Столбец 2 |\n| --- | --- |\n| Петя |  |\n|  |  |"),
                $"keyboard: {useKeyboard}");
        }
    }

    [AvaloniaTest]
    public void KeysAfterToolButtonClick_StillSubmitAndCancel()
    {
        foreach (var submit in new[] { true, false })
        {
            using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));
            var (dialog, confirmations) = OpenWithConfirmAnswer(host, answer: true);
            dialog.TableEditor.RowBoxes[0][0].Text = "Петя";
            var align = ToolButtons(dialog).First(button => (string?)ToolTip.GetTip(button) == "Выравнивание: по левому краю");
            align.Focus();
            Click(align);

            PressSubmitOrCancel(dialog, submit);

            Assert.That(dialog.IsVisible, Is.False, $"submit: {submit}");
            Assert.That(confirmations, Has.Count.EqualTo(submit ? 0 : 1), $"submit: {submit}");
            Assert.That(
                host.Editor.Questions[0].Prompt,
                Is.EqualTo(submit ? "| Столбец 1 | Столбец 2 |\n| :---: | --- |\n| Петя |  |\n|  |  |" : string.Empty),
                $"submit: {submit}");
        }
    }

    [AvaloniaTest]
    public void KeysAfterFocusLeavesTheEditor_StillSubmitAndCancel()
    {
        foreach (var submit in new[] { true, false })
        {
            using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));
            var (dialog, _) = OpenWithConfirmAnswer(host, answer: true);
            var align = ToolButtons(dialog).First();
            align.Focus();
            dialog.TableEditor.Load(PromptTableCodec.CreateDefault(), isEditingExisting: false);
            Assert.That(dialog.FocusManager?.GetFocusedElement(), Is.Not.InstanceOf<TextBox>(), "Rebuild drops the focused tool button");

            PressSubmitOrCancel(dialog, submit);

            Assert.That(dialog.IsVisible, Is.False, $"submit: {submit}");
            Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo(submit ? "| Столбец 1 | Столбец 2 |\n| --- | --- |\n|  |  |\n|  |  |" : string.Empty));
        }
    }

    private static IEnumerable<Button> ToolButtons(TableEditorWindow dialog) =>
        dialog.TableEditor.CellsGrid.GetVisualDescendants().OfType<Button>();

    private static void PressSubmitOrCancel(TableEditorWindow dialog, bool submit)
    {
        if (submit)
        {
            Press(dialog, PhysicalKey.Enter, RawInputModifiers.Control);
        }
        else
        {
            Press(dialog, PhysicalKey.Escape);
        }
    }

    private static (TableEditorWindow Dialog, List<string> Confirmations) OpenWithConfirmAnswer(EditorTestHost host, bool answer)
    {
        var (window, editor) = ShowEditor(host);
        editor.PromptBox.Focus();
        var dialog = OpenTableDialog(window, editor);
        var confirmations = new List<string>();
        dialog.ConfirmAsync = (title, _) =>
        {
            confirmations.Add(title);
            return Task.FromResult(answer);
        };
        return (dialog, confirmations);
    }

    private static void CloseVia(TableEditorWindow dialog, CloseRoute route)
    {
        switch (route)
        {
            case CloseRoute.Escape:
                dialog.TableEditor.RowBoxes[0][0].Focus();
                Press(dialog, PhysicalKey.Escape);
                break;
            case CloseRoute.CancelButton:
                Click(dialog.TableEditor.CancelButton);
                break;
            default:
                dialog.Close();
                Dispatcher.UIThread.RunJobs();
                break;
        }
    }

    private static Button ConfirmButton(ConfirmWindow confirm, string content) =>
        confirm.GetVisualDescendants().OfType<Button>().Single(button => (string?)button.Content == content);
}
