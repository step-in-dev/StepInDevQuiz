using Avalonia.Controls;
using Avalonia.VisualTree;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal static class QuestionListHelpers
{
    public static Button FindQuestionDeleteButton(ItemsControl questionsList, int index)
    {
        var card = FindQuestionCard(questionsList, index);
        var deleteButton = card.GetVisualDescendants()
            .OfType<Button>()
            .FirstOrDefault(button => Equals(ToolTip.GetTip(button), "Удалить"));
        Assert.That(deleteButton, Is.Not.Null, "Question delete button should be present");
        return deleteButton!;
    }

    public static Border FindQuestionCard(ItemsControl questionsList, int index)
    {
        var container = questionsList.ContainerFromIndex(index);
        Assert.That(container, Is.Not.Null, "Question container should be materialized");

        var card = container!.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("question-card"));
        Assert.That(card, Is.Not.Null, "Question card should be present");
        return card!;
    }

    public static IReadOnlyList<Panel> FindChoiceSlots(ItemsControl questionsList, int questionIndex)
    {
        var card = FindQuestionCard(questionsList, questionIndex);
        return card.GetVisualDescendants()
            .OfType<Panel>()
            .Where(panel => panel.Classes.Contains("choice-slot"))
            .ToList();
    }
}
