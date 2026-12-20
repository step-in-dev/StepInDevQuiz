using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizEditorReadinessTests
{
    [Test]
    public void ReadinessIssueMessages_MirrorsIssueMessages_WhenNotReady()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());

        Assert.That(host.Editor.IsReady, Is.False);
        Assert.That(
            host.Editor.ReadinessIssueMessages,
            Is.EqualTo(host.Editor.ReadinessIssues.Select(issue => issue.Message).ToList()));
        Assert.That(host.Editor.ReadinessIssueMessages, Does.Contain("В тесте нет вопросов."));
    }

    [Test]
    public void ReadinessIssueMessages_IsEmpty_WhenReady()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());

        Assert.That(host.Editor.IsReady, Is.True);
        Assert.That(host.Editor.ReadinessIssueMessages, Is.Empty);
        Assert.That(
            host.Editor.ReadinessIssueMessages,
            Is.EqualTo(host.Editor.ReadinessIssues.Select(issue => issue.Message).ToList()));
    }

    [Test]
    public void TakeInBrowserCommand_CanExecute_FollowsReadiness()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());

        Assert.That(host.Editor.TakeInBrowserCommand.CanExecute(null), Is.False);

        host.Editor.AddQuestionCommand.Execute(null);
        var question = host.Editor.Questions[0];
        question.Prompt = "Pick one";
        question.Choices[0].Text = "A";
        question.Choices[0].IsCorrect = true;
        question.Choices[1].Text = "B";

        Assert.That(host.Editor.IsReady, Is.True);
        Assert.That(host.Editor.TakeInBrowserCommand.CanExecute(null), Is.True);
        Assert.That(host.Editor.ReadinessIssueMessages, Is.Empty);
    }

    [Test]
    public void ReadinessIssueMessages_StayInSync_WhenReadinessIssuesAreAssigned()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());

        host.Editor.ReadinessIssues = [new QuizIssue(null, null, "В тесте нет вопросов.")];

        Assert.That(host.Editor.IsReady, Is.False);
        Assert.That(host.Editor.ReadinessIssueMessages, Has.Count.EqualTo(1));
        Assert.That(host.Editor.ReadinessIssueMessages[0], Is.EqualTo("В тесте нет вопросов."));
    }
}
