using Avalonia;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Pure insert-index math for choice-list drag-and-drop (slots already Y-sorted).
/// </summary>
internal static class ChoiceDropInsertIndex
{
    public static bool TryResolve(
        IReadOnlyList<(ChoiceEditorViewModel Choice, Rect Bounds)> slotsOrderedByY,
        double positionY,
        QuestionEditorViewModel question,
        out int insertIndex)
    {
        insertIndex = 0;
        if (slotsOrderedByY.Count == 0)
        {
            return false;
        }

        foreach (var (choice, bounds) in slotsOrderedByY)
        {
            var index = question.Choices.IndexOf(choice);
            if (index < 0)
            {
                continue;
            }

            if (positionY < bounds.Y)
            {
                insertIndex = index;
                return true;
            }

            if (positionY < bounds.Bottom)
            {
                insertIndex = positionY >= bounds.Y + bounds.Height / 2
                    ? index + 1
                    : index;
                return true;
            }
        }

        insertIndex = question.Choices.Count;
        return true;
    }
}
