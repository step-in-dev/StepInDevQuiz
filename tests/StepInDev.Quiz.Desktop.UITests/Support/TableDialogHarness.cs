using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests.Support;

/// <summary>Opens the prompt editor's modal table dialog and drives it like a teacher would.</summary>
internal static class TableDialogHarness
{
    /// <summary>
    /// Hosts <see cref="PromptEditorControl"/> directly without constructing a full <see cref="QuizEditorView"/>.
    /// </summary>
    public static (Window Window, PromptEditorControl Editor) ShowEditor(EditorTestHost host)
    {
        var editor = new PromptEditorControl { DataContext = host.Editor.Questions[0] };
        var window = new Window
        {
            Width = 640,
            Height = 400,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, editor);
    }

    public static (Window Window, PromptEditorControl Editor) ShowQuizEditor(EditorTestHost host)
    {
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = new QuizEditorView { DataContext = host.Editor },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, window.GetVisualDescendants().OfType<PromptEditorControl>().First());
    }

    public static TableEditorWindow OpenTableDialog(Window owner, PromptEditorControl editor)
    {
        Click(editor.TableButton);
        var dialog = owner.OwnedWindows.OfType<TableEditorWindow>().Single();
        Assert.That(dialog.IsVisible, Is.True, "Table dialog should be shown");
        return dialog;
    }

    public static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    public static void Press(TopLevel window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    public static void SetClipboardText(TopLevel window, string text)
    {
        var clipboard = window.Clipboard;
        Assert.That(clipboard, Is.Not.Null, "Window clipboard should be available");
        clipboard!.SetTextAsync(text).GetAwaiter().GetResult();
        Dispatcher.UIThread.RunJobs();
    }
}
