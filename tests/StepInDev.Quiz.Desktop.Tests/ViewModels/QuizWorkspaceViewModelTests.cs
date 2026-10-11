using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizWorkspaceViewModelTests
{
    [Test]
    public void SetCopiedQuestion_EmptyPrompt_UsesFallbackPreview()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz());
        var draft = QuizDraftFixtures.SingleChoiceQuestion(prompt: "   ");

        host.Workspace.SetCopiedQuestion(draft);

        Assert.That(host.Workspace.HasCopiedQuestion, Is.True);
        Assert.That(host.Workspace.CopiedQuestionPreview, Is.EqualTo("без формулировки"));
    }

    [Test]
    public void SetCopiedQuestion_ShortPrompt_WrapsInGuillemets()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz());
        var draft = QuizDraftFixtures.SingleChoiceQuestion(prompt: "Short");

        host.Workspace.SetCopiedQuestion(draft);

        Assert.That(host.Workspace.CopiedQuestionPreview, Is.EqualTo("«Short»"));
    }

    [Test]
    public void SetCopiedQuestion_LongPrompt_TruncatesPreview()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz());
        var prompt = new string('x', QuestionDraftClipboard.PreviewMaxLength + 10);
        var draft = QuizDraftFixtures.SingleChoiceQuestion(prompt: prompt);

        host.Workspace.SetCopiedQuestion(draft);

        var expectedBody = new string('x', QuestionDraftClipboard.PreviewMaxLength - 1);
        Assert.That(host.Workspace.CopiedQuestionPreview, Is.EqualTo($"«{expectedBody}…»"));
    }
}
