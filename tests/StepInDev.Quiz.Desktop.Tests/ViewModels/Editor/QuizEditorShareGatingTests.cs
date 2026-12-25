using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizEditorShareGatingTests
{
    [Test]
    public void CopyQuizUrlCommand_UpdatesCanExecuteWhenReadinessFlips()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var changedCount = 0;
        host.Editor.CopyQuizUrlCommand.CanExecuteChanged += (_, _) => changedCount++;

        Assert.That(host.Editor.IsReady, Is.False);
        Assert.That(host.Editor.CopyQuizUrlCommand.CanExecute(null), Is.False);

        host.Editor.AddQuestionCommand.Execute(null);
        var question = host.Editor.Questions[0];
        question.Prompt = "2 + 2 = ?";
        question.Choices[0].Text = "4";
        question.Choices[1].Text = "5";
        question.Choices[0].IsCorrect = true;

        Assert.That(host.Editor.IsReady, Is.True);
        Assert.That(host.Editor.CopyQuizUrlCommand.CanExecute(null), Is.True);
        Assert.That(changedCount, Is.GreaterThan(0));
    }
}
