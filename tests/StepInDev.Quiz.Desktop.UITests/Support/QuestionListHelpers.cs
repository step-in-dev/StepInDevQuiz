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

    public static IReadOnlyList<Border> FindChoiceSlots(ItemsControl questionsList, int questionIndex)
    {
        var card = FindQuestionCard(questionsList, questionIndex);
        return card.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("choice-slot"))
            .ToList();
    }

    public static Border FindChoiceDropHost(ItemsControl questionsList, int questionIndex)
    {
        var card = FindQuestionCard(questionsList, questionIndex);
        var host = card.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("choice-drop-host"));
        Assert.That(host, Is.Not.Null, "Choice drop host should be present");
        return host!;
    }

    public static ItemsControl FindChoicesList(Border dropHost)
    {
        Assert.That(dropHost.Child, Is.InstanceOf<ItemsControl>(), "Choices ItemsControl should be present");
        return (ItemsControl)dropHost.Child!;
    }

    public static Panel GetChoiceSlotContent(Border slot)
    {
        Assert.That(slot.Child, Is.InstanceOf<Panel>(), "Choice slot content panel should be present");
        return (Panel)slot.Child!;
    }
}
