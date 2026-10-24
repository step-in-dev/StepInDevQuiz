using StepInDev.Quiz.Application.Quizzes;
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

    [Test]
    public async Task NewQuiz_AfterStaleDeletedFolderSelection_CreatesAtRoot()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz());
        var staleFolder = new FolderNodeViewModel(Guid.NewGuid(), "Удалённая");
        host.Workspace.SetSelectedNodes([staleFolder]);
        host.Workspace.SelectedNode = null;

        await host.Workspace.LoadAsync();
        host.Notifier.Clear();
        await host.Workspace.NewQuizCommand.ExecuteAsync(null);

        Assert.That(host.Notifier.Errors, Is.Empty);
        Assert.That(host.Workspace.SelectedEditor, Is.Not.Null);
        Assert.That(host.Workspace.GetTargetFolderId(), Is.Null);
    }

    [Test]
    public async Task NewQuiz_WhenSaveFails_ToastsErrorOnce()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.SingleChoiceQuiz());
        host.Drafts.FailNextSaveCount = 1;
        host.Drafts.SaveFailureMessage = "Диск недоступен";
        host.Editor.Title = "Dirty before create";

        await host.Workspace.NewQuizCommand.ExecuteAsync(null);

        Assert.That(host.Editor.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));
        Assert.That(host.Workspace.SelectedEditor?.Id, Is.EqualTo(host.Editor.Id));
    }

    [Test]
    public void ResolveTargetFolderId_IgnoresSelectedNodesNotInTree()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz());
        var staleFolder = new FolderNodeViewModel(Guid.NewGuid(), "Удалённая");
        host.Workspace.SetSelectedNodes([staleFolder]);

        Assert.That(host.Workspace.GetTargetFolderId(), Is.Null);
    }

    [Test]
    public void ResolveTargetFolderId_UsesFolderStillPresentInTree()
    {
        using var host = new EditorTestHost(QuizDraftFixtures.EmptyQuiz());
        var folder = new FolderNodeViewModel(Guid.NewGuid(), "Папка");
        host.Workspace.TreeRoots.Add(folder);
        host.Workspace.SetSelectedNodes([folder]);

        Assert.That(host.Workspace.GetTargetFolderId(), Is.EqualTo(folder.Id));
    }

    [Test]
    public void TitleChange_ReordersRootQuizAmongSiblings()
    {
        var alpha = QuizDraftFixtures.EmptyQuiz("Alpha");
        var beta = QuizDraftFixtures.EmptyQuiz("Beta");
        using var host = new EditorTestHost(alpha);
        var alphaNode = new QuizNodeViewModel(new QuizLibraryEntry(alpha.Id, alpha.Title, alpha.UpdatedAt, null));
        var betaNode = new QuizNodeViewModel(new QuizLibraryEntry(beta.Id, beta.Title, beta.UpdatedAt, null));
        host.Workspace.TreeRoots.Add(alphaNode);
        host.Workspace.TreeRoots.Add(betaNode);
        host.Workspace.SelectedNode = alphaNode;
        host.Workspace.SetSelectedNodes([alphaNode]);

        host.Editor.Title = "Zebra";

        Assert.That(
            host.Workspace.TreeRoots.OfType<QuizNodeViewModel>().Select(quiz => quiz.DisplayTitle).ToList(),
            Is.EqualTo(["Beta", "Zebra"]));
        Assert.That(host.Workspace.SelectedNode, Is.SameAs(alphaNode));
    }

    [Test]
    public void TitleChange_ReordersQuizInsideFolder()
    {
        var folderId = Guid.NewGuid();
        var alpha = QuizDraftFixtures.EmptyQuiz("Alpha");
        var beta = QuizDraftFixtures.EmptyQuiz("Beta");
        using var host = new EditorTestHost(alpha);
        var folder = new FolderNodeViewModel(folderId, "Папка");
        var alphaNode = new QuizNodeViewModel(
            new QuizLibraryEntry(alpha.Id, alpha.Title, alpha.UpdatedAt, folderId));
        var betaNode = new QuizNodeViewModel(
            new QuizLibraryEntry(beta.Id, beta.Title, beta.UpdatedAt, folderId));
        folder.Quizzes.Add(alphaNode);
        folder.Quizzes.Add(betaNode);
        host.Workspace.TreeRoots.Add(folder);
        host.Workspace.SelectedNode = alphaNode;
        host.Workspace.SetSelectedNodes([alphaNode]);

        host.Editor.Title = "Zebra";

        Assert.That(
            folder.Quizzes.Select(quiz => quiz.DisplayTitle).ToList(),
            Is.EqualTo(["Beta", "Zebra"]));
        Assert.That(host.Workspace.SelectedNode, Is.SameAs(alphaNode));
    }
}
