using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class ChoiceDragDropTests
{
    [AvaloniaTest]
    public void ChoiceDropHost_OwnsAllowDrop_SlotsDoNot()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "DnD host", prompt: "Перетащите"));
        var (_, questionsList) = ShowEditorWithList(host);

        var dropHost = QuestionListHelpers.FindChoiceDropHost(questionsList, questionIndex: 0);
        var slots = QuestionListHelpers.FindChoiceSlots(questionsList, questionIndex: 0);

        Assert.That(DragDrop.GetAllowDrop(dropHost), Is.True);
        Assert.That(slots, Has.Count.EqualTo(2));
        Assert.That(slots.Select(DragDrop.GetAllowDrop), Is.All.False);
    }

    [AvaloniaTest]
    public void ChoiceList_HitTestingCanBeSuppressed_SoHostReceivesDropsOverRowBody()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz(title: "DnD hit-test", prompt: "Перетащите"));
        var (_, questionsList) = ShowEditorWithList(host);

        var dropHost = QuestionListHelpers.FindChoiceDropHost(questionsList, questionIndex: 0);
        var choicesList = QuestionListHelpers.FindChoicesList(dropHost);
        Assert.That(choicesList.IsHitTestVisible, Is.True);

        // Mirrors ChoiceReorderInteraction hit-test suppress during an active choice drag:
        // Avalonia GetTarget only accepts the first Interactive if it has AllowDrop.
        choicesList.IsHitTestVisible = false;
        Dispatcher.UIThread.RunJobs();

        Assert.That(choicesList.IsHitTestVisible, Is.False);
        Assert.That(DragDrop.GetAllowDrop(dropHost), Is.True);
    }

    private static (Window Window, ItemsControl QuestionsList) ShowEditorWithList(EditorTestHost host)
    {
        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var questionsList = editor.FindControl<ItemsControl>("QuestionsList")
            ?? throw new AssertionException("QuestionsList should be present");
        return (window, questionsList);
    }
}
