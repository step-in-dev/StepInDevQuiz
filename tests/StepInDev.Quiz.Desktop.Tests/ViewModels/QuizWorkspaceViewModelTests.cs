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
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var content = QuizContentFixtures.SingleChoiceQuestion(prompt: "   ");

        host.Workspace.SetCopiedQuestion(content);

        Assert.That(host.Workspace.HasCopiedQuestion, Is.True);
        Assert.That(host.Workspace.CopiedQuestionPreview, Is.EqualTo("без формулировки"));
    }

    [Test]
    public void SetCopiedQuestion_ShortPrompt_WrapsInGuillemets()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var content = QuizContentFixtures.SingleChoiceQuestion(prompt: "Short");

        host.Workspace.SetCopiedQuestion(content);

        Assert.That(host.Workspace.CopiedQuestionPreview, Is.EqualTo("«Short»"));
    }

    [Test]
    public void SetCopiedQuestion_LongPrompt_TruncatesPreview()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var prompt = new string('x', QuestionClipboard.PreviewMaxLength + 10);
        var content = QuizContentFixtures.SingleChoiceQuestion(prompt: prompt);

        host.Workspace.SetCopiedQuestion(content);

        var expectedBody = new string('x', QuestionClipboard.PreviewMaxLength - 1);
        Assert.That(host.Workspace.CopiedQuestionPreview, Is.EqualTo($"«{expectedBody}…»"));
    }

    [Test]
    public void SwitchingExistingQuiz_PreservesResultsTab()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("A"));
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
            QuizContentFixtures.EmptyQuiz("B"));
        host.Workspace.AttachEditorForTests(second);

        Assert.That(host.Workspace.IsResultsTabSelected, Is.True);
        Assert.That(second.IsResultsTabSelected, Is.True);
        Assert.That(tabChanged, Is.EqualTo(0));
    }

    [Test]
    public async Task NewQuiz_WhileOnResultsTab_SwitchesToQuestionsTab()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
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
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var staleFolder = new LibraryFolderNodeViewModel(Guid.NewGuid(), "Удалённая");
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
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        host.QuizService.FailNextSaveCount = 1;
        host.QuizService.SaveFailureMessage = "Диск недоступен";
        host.Editor.Title = "Dirty before create";

        await host.Workspace.NewQuizCommand.ExecuteAsync(null);

        Assert.That(host.Editor.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));
        Assert.That(host.Workspace.SelectedEditor?.Id, Is.EqualTo(host.Editor.Id));
    }

    [Test]
    public void ResolveTargetFolderId_IgnoresSelectedNodesNotInTree()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var staleFolder = new LibraryFolderNodeViewModel(Guid.NewGuid(), "Удалённая");
        host.Workspace.SetSelectedNodes([staleFolder]);

        Assert.That(host.Workspace.GetTargetFolderId(), Is.Null);
    }

    [Test]
    public void ResolveTargetFolderId_UsesFolderStillPresentInTree()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var folder = new LibraryFolderNodeViewModel(Guid.NewGuid(), "Папка");
        host.Workspace.TreeRoots.Add(folder);
        host.Workspace.SetSelectedNodes([folder]);

        Assert.That(host.Workspace.GetTargetFolderId(), Is.EqualTo(folder.Id));
    }

    [Test]
    public async Task CreateVariantCommand_EnabledOnlyForSingleSelectedQuiz()
    {
        var quizA = QuizContentFixtures.SingleChoiceQuiz("A");
        var quizB = QuizContentFixtures.SingleChoiceQuiz("B");
        using var host = new EditorTestHost(quizA);
        host.QuizService.Seed(quizB);
        await host.Workspace.LoadAsync();

        var nodeA = host.Workspace.TreeRoots.OfType<QuizNodeViewModel>().Single(node => node.Id == quizA.Id);
        var nodeB = host.Workspace.TreeRoots.OfType<QuizNodeViewModel>().Single(node => node.Id == quizB.Id);

        host.Workspace.SetSelectedNodes([nodeA]);
        Assert.That(host.Workspace.IsSingleQuizSelected, Is.True);
        Assert.That(host.Workspace.CreateVariantCommand.CanExecute(null), Is.True);

        host.Workspace.SetSelectedNodes([nodeA, nodeB]);
        Assert.That(host.Workspace.IsSingleQuizSelected, Is.False);
        Assert.That(host.Workspace.CreateVariantCommand.CanExecute(null), Is.False);

        var folder = new LibraryFolderNodeViewModel(Guid.NewGuid(), "Папка");
        host.Workspace.TreeRoots.Insert(0, folder);
        host.Workspace.SetSelectedNodes([folder]);
        Assert.That(host.Workspace.IsSingleQuizSelected, Is.False);
        Assert.That(host.Workspace.CreateVariantCommand.CanExecute(null), Is.False);
    }

    [Test]
    public async Task TitleChange_ReordersRootQuizLaterAmongSiblings()
    {
        var alpha = QuizContentFixtures.EmptyQuiz("Alpha");
        var beta = QuizContentFixtures.EmptyQuiz("Beta");
        using var host = new EditorTestHost(alpha);
        host.QuizService.Seed(beta);

        await host.Workspace.LoadAsync();

        host.Editor.Title = "Zebra";

        Assert.That(RootQuizTitles(host), Is.EqualTo(["Beta", "Zebra"]));
        Assert.That(SelectedQuizId(host), Is.EqualTo(alpha.Id));
    }

    [Test]
    public async Task TitleChange_ReordersRootQuizEarlierAmongSiblings()
    {
        var zebra = QuizContentFixtures.EmptyQuiz("Zebra");
        var beta = QuizContentFixtures.EmptyQuiz("Beta");
        using var host = new EditorTestHost(zebra);
        host.QuizService.Seed(beta);

        await host.Workspace.LoadAsync();

        host.Editor.Title = "Alpha";

        Assert.That(RootQuizTitles(host), Is.EqualTo(["Alpha", "Beta"]));
        Assert.That(SelectedQuizId(host), Is.EqualTo(zebra.Id));
    }

    [Test]
    public async Task TitleChange_ReordersRootQuizAfterFolders()
    {
        var folderId = Guid.NewGuid();
        var alpha = QuizContentFixtures.EmptyQuiz("Alpha");
        var beta = QuizContentFixtures.EmptyQuiz("Beta");
        using var host = new EditorTestHost(alpha);
        host.Folders.Seed(new QuizFolderSummary(folderId, "Папка", QuizContentFixtures.CreatedAt));
        host.QuizService.Seed(beta);

        await host.Workspace.LoadAsync();

        Assert.That(host.Workspace.TreeRoots[0], Is.InstanceOf<LibraryFolderNodeViewModel>());
        Assert.That(RootQuizTitles(host), Is.EqualTo(["Alpha", "Beta"]));

        host.Editor.Title = "Zebra";

        Assert.That(host.Workspace.TreeRoots[0], Is.InstanceOf<LibraryFolderNodeViewModel>());
        Assert.That(RootQuizTitles(host), Is.EqualTo(["Beta", "Zebra"]));
        Assert.That(SelectedQuizId(host), Is.EqualTo(alpha.Id));
    }

    [Test]
    public async Task TitleChange_ReordersQuizInsideFolder()
    {
        var folderId = Guid.NewGuid();
        var alpha = QuizContentFixtures.EmptyQuiz("Alpha");
        var beta = QuizContentFixtures.EmptyQuiz("Beta");
        using var host = new EditorTestHost(alpha);
        host.Folders.Seed(new QuizFolderSummary(folderId, "Папка", QuizContentFixtures.CreatedAt));
        host.QuizService.Seed(alpha, folderId);
        host.QuizService.Seed(beta, folderId);

        await host.Workspace.LoadAsync();

        var folder = host.Workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single();
        Assert.That(folder.Items.Select(quiz => quiz.DisplayTitle).ToList(), Is.EqualTo(["Alpha", "Beta"]));

        host.Editor.Title = "Zebra";

        Assert.That(folder.Items.Select(quiz => quiz.DisplayTitle).ToList(), Is.EqualTo(["Beta", "Zebra"]));
        Assert.That(SelectedQuizId(host), Is.EqualTo(alpha.Id));
    }

    private static List<string> RootQuizTitles(EditorTestHost host) =>
        host.Workspace.TreeRoots.OfType<QuizNodeViewModel>().Select(quiz => quiz.DisplayTitle).ToList();

    private static Guid SelectedQuizId(EditorTestHost host)
    {
        Assert.That(host.Workspace.SelectedNode, Is.InstanceOf<QuizNodeViewModel>());
        return ((QuizNodeViewModel)host.Workspace.SelectedNode!).Id;
    }
}
