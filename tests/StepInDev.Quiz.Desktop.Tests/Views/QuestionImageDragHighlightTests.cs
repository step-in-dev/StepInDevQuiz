using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Tests.Views;

[TestFixture]
public sealed class QuestionImageDragHighlightTests
{
    [Test]
    public void Set_MarksQuestionAsDragOver()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var highlight = new QuestionImageDragHighlight();
        var question = host.Editor.Questions[0];

        highlight.Set(question);

        Assert.That(question.IsImageDragOver, Is.True);
    }

    [Test]
    public void Set_OnSecondQuestion_ClearsPrevious()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        host.Editor.AddQuestionCommand.Execute(null);
        var highlight = new QuestionImageDragHighlight();
        var first = host.Editor.Questions[0];
        var second = host.Editor.Questions[1];

        highlight.Set(first);
        highlight.Set(second);

        Assert.That(first.IsImageDragOver, Is.False);
        Assert.That(second.IsImageDragOver, Is.True);
    }

    [Test]
    public void Clear_ClearsFlagAndTracker()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var highlight = new QuestionImageDragHighlight();
        var question = host.Editor.Questions[0];
        highlight.Set(question);

        highlight.Clear(question);

        Assert.That(question.IsImageDragOver, Is.False);

        highlight.Set(question);
        Assert.That(question.IsImageDragOver, Is.True);
    }

    [Test]
    public void Reset_ClearsActiveHighlight()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var highlight = new QuestionImageDragHighlight();
        var question = host.Editor.Questions[0];
        highlight.Set(question);

        highlight.Reset();

        Assert.That(question.IsImageDragOver, Is.False);
    }
}
