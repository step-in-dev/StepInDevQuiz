using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;

/// <summary>
/// Prompt toolbar, preview, and table editor. Run with <c>STEPINDEV_SCREENSHOT_DIR</c> set to get PNGs.
/// </summary>
[TestFixture]
public sealed class PromptEditorScreenshots
{
    private const string RichPrompt =
        "Функция `f` вызывается в цикле:\n"
        + "```python\n"
        + "def f(x):\n"
        + "    # удвоение\n"
        + "    return x * 2\n"
        + "for i in range(3):\n"
        + "    print(f\"{i}: {f(i)}\")\n"
        + "```\n"
        + "|  | Пн | Вт |\n"
        + "| --- | :---: | ---: |\n"
        + "| Петя | `5` | 4 |\n"
        + "| Вася | 3 | 5 |\n"
        + "Что выведет программа?";

    [AvaloniaTest]
    public void Editor_PromptToolbar_CodeAndTableEdit()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(title: "Форматирование", prompt: RichPrompt));
        var (window, editor) = Show(host);

        Assert.That(editor.PromptBox.IsVisible, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-prompt-toolbar-code-and-table"));
    }

    [AvaloniaTest]
    public void Editor_PromptPreview_CodeTableAndInline()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(title: "Предпросмотр", prompt: RichPrompt));
        var (window, editor) = Show(host);

        editor.PreviewToggleButton.IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Assert.That(editor.PromptPreview.Blocks.Children, Has.Count.EqualTo(4));
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-prompt-preview-code-table-inline"));
    }

    [AvaloniaTest]
    public void Editor_TableEditorFlyout_Open()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(title: "Таблица", prompt: RichPrompt));
        var (window, editor) = Show(host);
        editor.PromptBox.Focus();
        editor.PromptBox.CaretIndex = RichPrompt.IndexOf("Петя", StringComparison.Ordinal);

        editor.TableButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.That(editor.TableEditor.IsEditingExisting, Is.True);
        Assert.DoesNotThrow(() => Screenshot.Capture(window, "editor-table-editor-flyout-open"));
    }

    private static (Window Window, PromptEditorControl Editor) Show(EditorTestHost host)
    {
        var window = ScreenshotHosts.ShowEditor(host);
        return (window, window.GetVisualDescendants().OfType<PromptEditorControl>().First());
    }
}
