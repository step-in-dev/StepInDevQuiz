using Avalonia.Controls;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal static class TakingSettingsHelpers
{
    public static T RequireBadge<T>(QuizEditorView editor, string name)
        where T : Control
    {
        var strip = editor.FindControl<QuizTakingSettingsStrip>("TakingSettingsStrip")
            ?? throw new AssertionException("TakingSettingsStrip should be present");
        return strip.FindControl<T>(name)
            ?? throw new AssertionException($"{name} should be present");
    }
}
