using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizEditorShareGatingTests
{
    [Test]
    public void CopyQuizUrlCommand_IsDisabledUntilQuizIsReady()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        Assert.That(host.Editor.IsReady, Is.False);
        Assert.That(host.Editor.CopyQuizUrlCommand.CanExecute(null), Is.False);

        using var readyHost = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        Assert.That(readyHost.Editor.IsReady, Is.True);
        Assert.That(readyHost.Editor.CopyQuizUrlCommand.CanExecute(null), Is.True);
    }
}
