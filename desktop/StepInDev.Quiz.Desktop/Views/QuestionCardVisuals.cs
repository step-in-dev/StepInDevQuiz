using Avalonia.Controls;
using Avalonia.VisualTree;

namespace StepInDev.Quiz.Desktop.Views;

internal static class QuestionCardVisuals
{
    public static Border? Find(Control container) =>
        container.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("question-card"));
}
