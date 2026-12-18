using Avalonia.Controls;

namespace StepInDev.Quiz.Desktop.Views;

internal static class GenerationDialogClosing
{
    public static void Bind(Window window, Func<bool> shouldCancelWindowClose)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(shouldCancelWindowClose);
        window.Closing += (_, e) => e.Cancel = shouldCancelWindowClose();
    }
}
