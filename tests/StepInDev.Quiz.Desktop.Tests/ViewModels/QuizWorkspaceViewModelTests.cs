using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Desktop.TestSupport;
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
        await host.Workspace.SelectNodeAsync(null);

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

        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Failed));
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

    [Test]
    public async Task LoadAsync_RestoresCollapsedQuizFolders()
    {
        var collapsedId = Guid.NewGuid();
        var expandedId = Guid.NewGuid();
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        host.Folders.Seed(new QuizFolderSummary(collapsedId, "Свёрнутая", QuizContentFixtures.CreatedAt));
        host.Folders.Seed(new QuizFolderSummary(expandedId, "Открытая", QuizContentFixtures.CreatedAt));
        await host.UiPreferences.Save(UiPreferences.Empty with { QuizCollapsedFolderIds = [collapsedId] });

        await host.Workspace.LoadAsync();

        Assert.That(Folder(host, collapsedId).IsExpanded, Is.False);
        Assert.That(Folder(host, expandedId).IsExpanded, Is.True);
    }

    [Test]
    public async Task ToggleFolder_WritesOnlyQuizCollapsedFolderIds()
    {
        var collapsedId = Guid.NewGuid();
        var expandedId = Guid.NewGuid();
        var crosswordId = Guid.NewGuid();
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        host.Folders.Seed(new QuizFolderSummary(collapsedId, "Свёрнутая", QuizContentFixtures.CreatedAt));
        host.Folders.Seed(new QuizFolderSummary(expandedId, "Открытая", QuizContentFixtures.CreatedAt));
        await host.UiPreferences.Save(UiPreferences.Empty with
        {
            Port = 12345,
            QuizCollapsedFolderIds = [collapsedId],
            CrosswordCollapsedFolderIds = [crosswordId]
        });
        await host.Workspace.LoadAsync();

        Folder(host, expandedId).IsExpanded = false;

        var preferences = await host.UiPreferences.Load();
        Assert.That(preferences.QuizCollapsedFolderIds, Is.EquivalentTo(new[] { collapsedId, expandedId }));
        Assert.That(preferences.CrosswordCollapsedFolderIds, Is.EqualTo(new[] { crosswordId }));
        Assert.That(preferences.Port, Is.EqualTo(12345));
    }

    [Test]
    public async Task LoadAsync_DropsStaleCollapsedQuizFolderIds()
    {
        var folderId = Guid.NewGuid();
        var staleId = Guid.NewGuid();
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        host.Folders.Seed(new QuizFolderSummary(folderId, "Папка", QuizContentFixtures.CreatedAt));
        await host.UiPreferences.Save(UiPreferences.Empty with
        {
            QuizCollapsedFolderIds = [folderId, staleId]
        });

        await host.Workspace.LoadAsync();

        Assert.That(Folder(host, folderId).IsExpanded, Is.False);
        var preferences = await host.UiPreferences.Load();
        Assert.That(preferences.QuizCollapsedFolderIds, Is.EqualTo(new[] { folderId }));
    }

    [Test]
    public async Task LoadAsync_OpenQuiz_KeepsCollapsedParentAndSavedCollapse()
    {
        var folderId = Guid.NewGuid();
        var quiz = QuizContentFixtures.EmptyQuiz("Вложенный");
        using var host = new EditorTestHost(quiz);
        host.Folders.Seed(new QuizFolderSummary(folderId, "Папка", QuizContentFixtures.CreatedAt));
        host.QuizService.Seed(quiz, folderId);
        await host.UiPreferences.Save(UiPreferences.Empty with { QuizCollapsedFolderIds = [folderId] });

        await host.Workspace.LoadAsync();

        Assert.That(Folder(host, folderId).IsExpanded, Is.False);
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.EqualTo(new[] { folderId }));

        await host.Workspace.LoadAsync();

        Assert.That(Folder(host, folderId).IsExpanded, Is.False);
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.EqualTo(new[] { folderId }));
        Assert.That(SelectedQuizId(host), Is.EqualTo(quiz.Id));
    }

    [Test]
    public async Task LoadAsync_KeepsUserCollapseOfOpenItemFolder()
    {
        var folderId = Guid.NewGuid();
        var quiz = QuizContentFixtures.EmptyQuiz("Вложенный");
        using var host = new EditorTestHost(quiz);
        host.Folders.Seed(new QuizFolderSummary(folderId, "Папка", QuizContentFixtures.CreatedAt));
        host.QuizService.Seed(quiz, folderId);
        await host.Workspace.LoadAsync();

        Folder(host, folderId).IsExpanded = false;
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.EqualTo(new[] { folderId }));

        await host.Workspace.LoadAsync();

        Assert.That(Folder(host, folderId).IsExpanded, Is.False);
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.EqualTo(new[] { folderId }));
        Assert.That(SelectedQuizId(host), Is.EqualTo(quiz.Id));
    }

    [Test]
    public async Task SelectQuizAsync_ExpandsCollapsedParentAndDropsSavedCollapse()
    {
        var parentId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var crosswordId = Guid.NewGuid();
        var quiz = QuizContentFixtures.EmptyQuiz("Вложенный");
        using var host = new EditorTestHost(quiz);
        host.Folders.Seed(new QuizFolderSummary(parentId, "Родитель", QuizContentFixtures.CreatedAt));
        host.Folders.Seed(new QuizFolderSummary(otherId, "Другая", QuizContentFixtures.CreatedAt));
        host.QuizService.Seed(quiz, parentId);
        await host.UiPreferences.Save(UiPreferences.Empty with
        {
            QuizCollapsedFolderIds = [parentId, otherId],
            CrosswordCollapsedFolderIds = [crosswordId]
        });
        await host.Workspace.LoadAsync();
        Assert.That(Folder(host, parentId).IsExpanded, Is.False);

        await host.Workspace.SelectQuizAsync(quiz.Id);

        Assert.That(Folder(host, parentId).IsExpanded, Is.True);
        Assert.That(Folder(host, otherId).IsExpanded, Is.False);
        Assert.That(SelectedQuizId(host), Is.EqualTo(quiz.Id));
        var preferences = await host.UiPreferences.Load();
        Assert.That(preferences.QuizCollapsedFolderIds, Is.EqualTo(new[] { otherId }));
        Assert.That(preferences.CrosswordCollapsedFolderIds, Is.EqualTo(new[] { crosswordId }));
    }

    [Test]
    public async Task SelectQuizAsync_ExpandsCollapsedCustomSection()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("Скрытый");
        using var host = new EditorTestHost(quiz);
        await host.Workspace.LoadAsync();
        host.Workspace.IsCustomSectionExpanded = false;

        await host.Workspace.SelectQuizAsync(quiz.Id);

        Assert.That(host.Workspace.IsCustomSectionExpanded, Is.True);
        Assert.That(SelectedQuizId(host), Is.EqualTo(quiz.Id));
    }

    [Test]
    public async Task SelectQuizAsync_EditDuringOpen_SavesThePreviousQuiz()
    {
        var first = QuizContentFixtures.SingleChoiceQuiz("Первый");
        var second = QuizContentFixtures.EmptyQuiz("Второй");
        using var host = new EditorTestHost(first);
        host.QuizService.Seed(second);
        await host.Workspace.LoadAsync();
        await host.Workspace.SelectQuizAsync(first.Id);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.QuizService.BeforeGetByIdAsync = async (id, _) =>
        {
            if (id != second.Id)
            {
                return;
            }

            entered.TrySetResult();
            await release.Task;
        };

        var switching = host.Workspace.SelectQuizAsync(second.Id);
        await entered.Task;
        Assert.That(host.Workspace.SelectedEditor, Is.Not.Null);
        Assert.That(host.Workspace.SelectedEditor!.Id, Is.EqualTo(first.Id));
        host.Workspace.SelectedEditor.Title = "Правка при переключении";
        release.TrySetResult();
        await switching;

        await WaitUntilAsync(() => host.QuizService.Quizzes[first.Id].Title == "Правка при переключении");
        Assert.That(host.QuizService.Quizzes[first.Id].Title, Is.EqualTo("Правка при переключении"));
    }

    [Test]
    public async Task OpenEditorReadiness_UpdatesTreeNotReadyIndicatorAndTooltip()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("Черновик");
        using var host = new EditorTestHost(quiz);
        await host.Workspace.LoadAsync();
        await host.Workspace.SelectQuizAsync(quiz.Id);
        var node = host.Workspace.TreeRoots.OfType<QuizNodeViewModel>().Single(item => item.Id == quiz.Id);

        Assert.That(host.Workspace.SelectedEditor!.IsReady, Is.False);
        Assert.That(node.ShowNotReadyIndicator, Is.True);
        Assert.That(node.ToolTipText, Does.Contain("Не готов к прохождению"));

        host.Workspace.SelectedEditor.AddQuestionCommand.Execute(null);
        var question = host.Workspace.SelectedEditor.Questions[0];
        question.Prompt = "Столица?";
        question.Choices[0].Text = "Минск";
        question.Choices[0].IsCorrect = true;
        question.Choices[1].Text = "Брест";

        Assert.That(host.Workspace.SelectedEditor.IsReady, Is.True);
        Assert.That(node.ShowNotReadyIndicator, Is.False);
        Assert.That(node.ToolTipText, Does.Not.Contain("Не готов к прохождению"));
    }

    [Test]
    public async Task DeleteSelected_OpenDirtyQuiz_CancelsPendingSave()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("Черновик");
        using var host = new EditorTestHost(quiz);
        await host.Workspace.LoadAsync();
        await host.Workspace.SelectQuizAsync(quiz.Id);
        Assert.That(host.Workspace.SelectedEditor, Is.Not.Null);
        host.Workspace.SelectedEditor!.Title = "Правка перед удалением";
        host.Workspace.ConfirmAsync = (_, _) => Task.FromResult(true);

        await host.Workspace.DeleteSelectedCommand.ExecuteAsync(null);
        await Task.Delay(500);

        Assert.That(host.QuizService.Quizzes.ContainsKey(quiz.Id), Is.False);
        Assert.That(host.Workspace.SelectedEditor, Is.Null);
        Assert.That(host.Notifier.Errors, Is.Empty);
        Assert.That(host.Shell.SaveState, Is.EqualTo(SaveState.Idle));
    }

    [Test]
    public async Task DeleteSelected_SaveDuringDelete_DoesNotToastMissingQuiz()
    {
        var quiz = QuizContentFixtures.EmptyQuiz("Черновик");
        using var host = new EditorTestHost(quiz);
        await host.Workspace.LoadAsync();
        await host.Workspace.SelectQuizAsync(quiz.Id);
        Assert.That(host.Workspace.SelectedEditor, Is.Not.Null);
        host.Workspace.SelectedEditor!.Title = "Правка перед удалением";
        host.Workspace.ConfirmAsync = (_, _) => Task.FromResult(true);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.QuizService.AfterDeleteAsync = async () =>
        {
            entered.TrySetResult();
            await release.Task;
        };

        var deleting = host.Workspace.DeleteSelectedCommand.ExecuteAsync(null);
        await entered.Task;
        await Task.Delay(500);
        release.TrySetResult();
        await deleting;

        Assert.That(host.QuizService.Quizzes.ContainsKey(quiz.Id), Is.False);
        Assert.That(host.Workspace.SelectedEditor, Is.Null);
        Assert.That(host.Notifier.Errors, Is.Empty);
    }

    [Test]
    public async Task ToggleFolder_DuringRebuild_KeepsTheClick()
    {
        var folderId = Guid.NewGuid();
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        host.Folders.Seed(new QuizFolderSummary(folderId, "Папка", QuizContentFixtures.CreatedAt));
        await host.Workspace.LoadAsync();
        var folder = Folder(host, folderId);
        Assert.That(folder.IsExpanded, Is.True);

        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var hold = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Folders.ListEntered = entered;
        host.Folders.HoldList = hold;

        var rebuild = host.Workspace.NewQuizCommand.ExecuteAsync(null);
        await entered.Task;
        host.Folders.ListEntered = null;
        host.Folders.HoldList = null;
        folder.IsExpanded = false;
        hold.SetResult(true);
        await rebuild;

        Assert.That(Folder(host, folderId).IsExpanded, Is.False);
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.EqualTo(new[] { folderId }));
    }

    [Test]
    public async Task ToggleFolder_FailedSave_RetriesOnNextRebuild()
    {
        var folderId = Guid.NewGuid();
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        host.Folders.Seed(new QuizFolderSummary(folderId, "Папка", QuizContentFixtures.CreatedAt));
        await host.Workspace.LoadAsync();
        host.UiPreferences.FailNextUpdateCount = 1;
        host.UiPreferences.UpdateFailureMessage = "Диск недоступен";

        Folder(host, folderId).IsExpanded = false;

        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.Empty);

        host.Notifier.Clear();
        await host.Workspace.NewQuizCommand.ExecuteAsync(null);

        Assert.That(host.Notifier.Errors, Is.Empty);
        Assert.That(Folder(host, folderId).IsExpanded, Is.False);
        Assert.That((await host.UiPreferences.Load()).QuizCollapsedFolderIds, Is.EqualTo(new[] { folderId }));
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("Condition was not met within 2 seconds.");
    }

    private static LibraryFolderNodeViewModel Folder(EditorTestHost host, Guid id) =>
        host.Workspace.TreeRoots.OfType<LibraryFolderNodeViewModel>().Single(folder => folder.Id == id);

    private static List<string> RootQuizTitles(EditorTestHost host) =>
        host.Workspace.TreeRoots.OfType<QuizNodeViewModel>().Select(quiz => quiz.DisplayTitle).ToList();

    private static Guid SelectedQuizId(EditorTestHost host)
    {
        Assert.That(host.Workspace.SelectedNode, Is.InstanceOf<QuizNodeViewModel>());
        return ((QuizNodeViewModel)host.Workspace.SelectedNode!).Id;
    }
}
