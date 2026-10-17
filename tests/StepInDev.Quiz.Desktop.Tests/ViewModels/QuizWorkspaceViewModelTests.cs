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

    [Test]
    public void SwitchingExistingQuiz_PreservesResultsTab()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz("A"));
        host.Workspace.IsResultsTabSelected = true;
        var tabChanged = 0;
        host.Workspace.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(QuizWorkspaceViewModel.IsResultsTabSelected))
            {
                tabChanged++;
            }
        };

        var second = new QuizEditorViewModel(
            host.Shell,
            host.Workspace,
            QuizDraftFixtures.EmptyQuiz("B"));
        host.Workspace.AttachEditorForTests(second);

        Assert.That(host.Workspace.IsResultsTabSelected, Is.True);
        Assert.That(second.IsResultsTabSelected, Is.True);
        Assert.That(tabChanged, Is.EqualTo(0));
    }

    [Test]
    public async Task NewQuiz_WhileOnResultsTab_SwitchesToQuestionsTab()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz());
        host.Workspace.IsResultsTabSelected = true;

        await host.Workspace.NewQuizCommand.ExecuteAsync(null);

        Assert.That(host.Workspace.IsResultsTabSelected, Is.False);
        Assert.That(host.Workspace.SelectedEditor, Is.Not.Null);
        Assert.That(host.Workspace.SelectedEditor!.IsQuestionsTabSelected, Is.True);
        Assert.That(host.Workspace.SelectedEditor.Id, Is.Not.EqualTo(host.Editor.Id));
    }
}
