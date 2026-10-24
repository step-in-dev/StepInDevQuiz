using Avalonia.Input;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Keeps Up/Down inside question prompt and answer <see cref="Avalonia.Controls.TextBox"/>es.
/// Avalonia leaves those keys unhandled when the caret cannot move, so window directional
/// navigation would otherwise steal focus (scroll the question list, then select «Настройки»).
/// </summary>
internal static class QuestionFieldKeyboard
{
    public static void KeepArrowKeysInField(KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down)
        {
            e.Handled = true;
        }
    }
}
