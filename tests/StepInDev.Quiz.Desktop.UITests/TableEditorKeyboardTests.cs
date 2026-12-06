using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;
using static StepInDev.Quiz.Desktop.UITests.Support.TableDialogHarness;

namespace StepInDev.Quiz.Desktop.UITests;

/// <summary>Table editor focus, spreadsheet-style keys, and pasting an Excel range into a cell.</summary>
[TestFixture]
public sealed class TableEditorKeyboardTests
{
    private static readonly string[] PastedHeaderRow = ["X", "Y", "Z"];
    private static readonly string[] PastedBodyRow = ["1", "2", "3"];

    [AvaloniaTest]
    public void OpenNewTable_SelectsFirstHeader()
    {
        using var host = NewHost();
        var dialog = OpenNewTable(host);
        var header = dialog.TableEditor.HeaderBoxes[0];

        Assert.That(header.IsFocused, Is.True);
        Assert.That(header.SelectedText, Is.EqualTo("Столбец 1"));
    }

    [AvaloniaTest]
    public void AddRowAndAddColumn_FocusTheNewCells()
    {
        using var host = NewHost();
        var table = OpenNewTable(host).TableEditor;

        Click(table.AddRowButton);
        Assert.That(table.RowBoxes[^1][0].IsFocused, Is.True, "New row focuses its first cell");

        Click(table.AddColumnButton);
        Assert.That(table.HeaderBoxes[^1].IsFocused, Is.True, "New column focuses its header");
        Assert.That(table.HeaderBoxes[^1].SelectedText, Is.EqualTo("Столбец 3"));
    }

    [AvaloniaTest]
    public void Enter_MovesDown_AndAddsRowFromLastRow()
    {
        using var host = NewHost();
        var dialog = OpenNewTable(host);
        var table = dialog.TableEditor;
        table.HeaderBoxes[1].Focus();

        Press(dialog, PhysicalKey.Enter);
        Assert.That(table.RowBoxes[0][1].IsFocused, Is.True);
        Press(dialog, PhysicalKey.Enter);
        Assert.That(table.RowBoxes[1][1].IsFocused, Is.True);
        Press(dialog, PhysicalKey.Enter);

        Assert.That(table.BodyRowCount, Is.EqualTo(3));
        Assert.That(table.RowBoxes[2][1].IsFocused, Is.True);
        Assert.That(dialog.IsVisible, Is.True, "Enter must not submit");
    }

    [AvaloniaTest]
    public void ShiftEnter_MovesUp_AndSkipsDisabledRowHeaderCorner()
    {
        using var host = NewHost();
        var dialog = OpenNewTable(host);
        var table = dialog.TableEditor;
        table.RowBoxes[1][1].Focus();

        Press(dialog, PhysicalKey.Enter, RawInputModifiers.Shift);
        Assert.That(table.RowBoxes[0][1].IsFocused, Is.True);

        EnableRowHeaders(table);
        table.RowBoxes[0][0].Focus();
        Press(dialog, PhysicalKey.Enter, RawInputModifiers.Shift);
        Assert.That(table.RowBoxes[0][0].IsFocused, Is.True);
    }

    [AvaloniaTest]
    public void Tab_WalksCellsSkippingToolButtons_AndAddsRowFromLastCell()
    {
        using var host = NewHost();
        var dialog = OpenNewTable(host);
        var table = dialog.TableEditor;
        TextBox[] expected = [table.HeaderBoxes[1], table.RowBoxes[0][0], table.RowBoxes[0][1], table.RowBoxes[1][0], table.RowBoxes[1][1]];
        table.HeaderBoxes[0].Focus();

        foreach (var next in expected)
        {
            Press(dialog, PhysicalKey.Tab);
            Assert.That(next.IsFocused, Is.True);
        }

        Press(dialog, PhysicalKey.Tab);
        Assert.That(table.BodyRowCount, Is.EqualTo(3));
        Assert.That(table.RowBoxes[2][0].IsFocused, Is.True);
    }

    [AvaloniaTest]
    public void FullHeightTable_TabLeavesForFooter_EnterStaysOnLastRow()
    {
        using var host = NewHost();
        var dialog = OpenNewTable(host);
        var table = dialog.TableEditor;
        table.Load(PromptTableCodec.CreateDefault(bodyRows: PromptTableCodec.MaxBodyRows), isEditingExisting: false);
        var lastRow = table.RowBoxes[^1];

        lastRow[0].Focus();
        Press(dialog, PhysicalKey.Enter);
        Assert.That(lastRow[0].IsFocused, Is.True, "Enter on the last allowed row stays put");

        lastRow[^1].Focus();
        Press(dialog, PhysicalKey.Tab);
        Assert.That(table.CancelButton.IsFocused, Is.True, "Tab from the bottom-right cell goes to the footer");
        Assert.That(table.BodyRowCount, Is.EqualTo(PromptTableCodec.MaxBodyRows));
    }

    [AvaloniaTest]
    public void ShiftTab_WalksBack_AndLeavesGridInsteadOfFocusingCorner()
    {
        using var host = NewHost();
        var dialog = OpenNewTable(host);
        var table = dialog.TableEditor;
        EnableRowHeaders(table);
        table.RowBoxes[0][0].Focus();

        Press(dialog, PhysicalKey.Tab, RawInputModifiers.Shift);
        Assert.That(table.HeaderBoxes[1].IsFocused, Is.True);

        Press(dialog, PhysicalKey.Tab, RawInputModifiers.Shift);
        Assert.That(table.HeaderBoxes[1].IsFocused, Is.False);
        Assert.That(table.HeaderBoxes[0].IsFocused, Is.False);
        Assert.That(table.BodyRowCount, Is.EqualTo(2));
    }

    [AvaloniaTest]
    public void PasteRange_IntoCell_GrowsTableAndKeepsHiddenFirstHeader()
    {
        using var host = NewHost();
        var dialog = OpenNewTable(host);
        var table = dialog.TableEditor;
        table.HeaderBoxes[0].Text = "Имя";
        EnableRowHeaders(table);
        var cell = table.RowBoxes[0][0];
        cell.Focus();

        SetClipboardText(dialog, "X\tY\tZ\r\n1\t2\t3\r\n");
        cell.Paste();
        UiPump.Until(() => table.ColumnCount == 3, TimeSpan.FromSeconds(2));

        Assert.That(table.RowBoxes[0].Select(static box => box.Text), Is.EqualTo(PastedHeaderRow));
        Assert.That(table.RowBoxes[1].Select(static box => box.Text), Is.EqualTo(PastedBodyRow));
        Assert.That(table.BodyRowCount, Is.EqualTo(2));
        Assert.That(table.RowBoxes[1][2].IsFocused, Is.True, "Focus lands on the last pasted cell");
        Assert.That(table.HasUnsavedChanges, Is.True);

        table.RowHeadersCheckBox.IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        Assert.That(table.HeaderBoxes[0].Text, Is.EqualTo("Имя"));
    }

    [AvaloniaTest]
    public void PasteRangeWithRowLabels_IntoFirstHeader_TurnsRowHeadersOn()
    {
        using var host = NewHost();
        var dialog = OpenNewTable(host);
        var table = dialog.TableEditor;
        var header = table.HeaderBoxes[0];
        header.Focus();

        SetClipboardText(dialog, "\tПн\tВт\r\nПетя\t5\t4\r\n");
        header.Paste();
        UiPump.Until(() => table.ColumnCount == 3, TimeSpan.FromSeconds(2));
        Click(table.SubmitButton);

        Assert.That(table.RowHeadersCheckBox.IsChecked, Is.True);
        Assert.That(
            host.Editor.Questions[0].Prompt,
            Is.EqualTo("|  | Пн | Вт |\n| --- | --- | --- |\n| Петя | 5 | 4 |\n|  |  |  |"));
    }

    [AvaloniaTest]
    public void PasteRangeBeyondLimits_ShowsWhatWasDropped()
    {
        using var host = NewHost();
        var dialog = OpenNewTable(host);
        var table = dialog.TableEditor;
        var cell = table.RowBoxes[0][0];
        cell.Focus();
        Assert.That(table.HintText.Text, Does.StartWith("Таблицу из Excel"));

        SetClipboardText(dialog, string.Join('\t', Enumerable.Range(1, 10)));
        cell.Paste();
        UiPump.Until(() => table.ColumnCount == 8, TimeSpan.FromSeconds(2));

        Assert.That(table.HintText.Text, Is.EqualTo("Вставлено не всё: в таблице может быть не больше 8 столбцов и 15 строк"));
        Assert.That(table.HintText.Classes, Does.Contain("truncated"));
    }

    [AvaloniaTest]
    public void PastePlainText_IntoCell_PastesIntoThatCellOnly()
    {
        foreach (var clipboardText in new[] { "привет", "привет\r\n" })
        {
            using var host = NewHost();
            var dialog = OpenNewTable(host);
            var table = dialog.TableEditor;
            var cell = table.RowBoxes[0][0];
            cell.Focus();

            SetClipboardText(dialog, clipboardText);
            cell.Paste();
            UiPump.Until(() => !string.IsNullOrEmpty(cell.Text), TimeSpan.FromSeconds(2));

            Assert.That(cell.Text, Is.EqualTo("привет"), clipboardText);
            Assert.That(table.ColumnCount, Is.EqualTo(2));
            Assert.That(table.BodyRowCount, Is.EqualTo(2));
            Assert.That(table.RowBoxes[0][1].Text, Is.Empty);
        }
    }

    private static EditorTestHost NewHost() =>
        new(QuizContentFixtures.SingleChoiceQuiz(prompt: string.Empty));

    private static TableEditorWindow OpenNewTable(EditorTestHost host)
    {
        var (window, editor) = ShowEditor(host);
        editor.PromptBox.Focus();
        var dialog = OpenTableDialog(window, editor);
        Dispatcher.UIThread.RunJobs();
        return dialog;
    }

    private static void EnableRowHeaders(TableEditorControl table)
    {
        table.RowHeadersCheckBox.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
    }
}
