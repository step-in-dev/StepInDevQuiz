using Avalonia.Controls;
using Avalonia.Input;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Keyboard handling for question prompt and answer <see cref="TextBox"/>es.
/// Up/Down stay inside the field: Avalonia leaves those keys unhandled when the caret cannot move,
/// so window directional navigation would otherwise steal focus (scroll the question list, then
/// select «Настройки»). Ctrl+E / Ctrl+Shift+E insert inline code and a code block.
/// </summary>
internal static class QuestionFieldKeyboard
{
    public static void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        KeepArrowKeysInField(e);
        HandleFormattingKeyDown(sender, e);
    }

    public static void KeepArrowKeysInField(KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down)
        {
            e.Handled = true;
        }
    }

    public static void HandleFormattingKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.E || sender is not TextBox box)
        {
            return;
        }

        if (e.KeyModifiers == KeyModifiers.Control)
        {
            e.Handled = true;
            TextBoxFormatting.ToggleInlineCode(box);
        }
        else if (e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift))
        {
            e.Handled = true;
            TextBoxFormatting.InsertCodeBlock(box, TextBoxFormatting.LastCodeLanguage);
        }
    }
}
