using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class QuizEditorViewModelTests
{
    [Test]
    public void Constructor_LoadsContent_WithoutDirtyFlag()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(1));
        Assert.That(host.Editor.IsDirty, Is.False);
        Assert.That(host.Editor.Title, Is.EqualTo("Ready quiz"));
        Assert.That(
            host.Editor.IsReady,
            Is.EqualTo(QuizContentReadiness.IsReady(host.Editor.ToContent())));
    }

    [Test]
    public void AddQuestion_StopsAtMaxQuestionsPerQuiz()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());

        while (host.Editor.Questions.Count < QuizLimits.MaxQuestionsPerQuiz)
        {
            Assert.That(host.Editor.CanAddQuestion, Is.True);
            host.Editor.AddQuestionCommand.Execute(null);
        }

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(QuizLimits.MaxQuestionsPerQuiz));
        Assert.That(host.Editor.CanAddQuestion, Is.False);
        Assert.That(host.Editor.AddQuestionCommand.CanExecute(null), Is.False);
        host.Editor.AddQuestionCommand.Execute(null);
        Assert.That(host.Editor.Questions, Has.Count.EqualTo(QuizLimits.MaxQuestionsPerQuiz));
    }

    [Test]
    public void Constructor_EmptyQuiz_ReportsNotReady()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());

        Assert.That(host.Editor.IsReady, Is.False);
        Assert.That(host.Editor.HasReadinessIssues, Is.True);
        Assert.That(host.Editor.ReadinessIssues, Is.Not.Empty);
    }

    [Test]
    public void Constructor_ReadyQuiz_QuestionHasNoReadinessIssues()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());

        Assert.That(host.Editor.IsReady, Is.True);
        Assert.That(host.Editor.Questions[0].HasReadinessIssues, Is.False);
    }

    [Test]
    public void IncompleteQuestion_ReportsPerQuestionReadinessIssues_UntilFixed()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        host.Editor.AddQuestionCommand.Execute(null);
        var question = host.Editor.Questions[0];

        Assert.That(question.HasReadinessIssues, Is.True);

        question.Prompt = "Pick one";
        question.Choices[0].Text = "A";
        question.Choices[0].IsCorrect = true;
        question.Choices[1].Text = "B";

        Assert.That(host.Editor.IsReady, Is.True);
        Assert.That(question.HasReadinessIssues, Is.False);
    }

    [Test]
    public void TitleChange_MarksDirty_AndRefreshesReadiness()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz("Old"));

        host.Editor.Title = "New title";

        Assert.That(host.Editor.IsDirty, Is.True);
        Assert.That(host.Editor.ToContent().Title, Is.EqualTo("New title"));
    }

    [Test]
    public void AddQuestion_AppendsAndNumbersQuestions()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var added = 0;
        host.Editor.QuestionAdded += (_, _) => added++;

        host.Editor.AddQuestionCommand.Execute(null);

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(1));
        Assert.That(host.Editor.Questions[0].DisplayNumber, Is.EqualTo(1));
        Assert.That(added, Is.EqualTo(1));
        Assert.That(host.Editor.IsDirty, Is.True);
    }

    [Test]
    public void MoveAndRemoveQuestion_UpdatesOrderAndDisplayNumbers()
    {
        var q1 = QuizContentFixtures.SingleChoiceQuestion("First");
        var q2 = QuizContentFixtures.SingleChoiceQuestion("Second");
        var content = new QuizContent(
            Guid.NewGuid(),
            "Two questions",
            "AAAA2B",
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt,
            [q1, q2]);

        using var host = new EditorTestHost(content);
        var first = host.Editor.Questions[0];
        var second = host.Editor.Questions[1];
        QuestionEditorViewModel? moved = null;
        var moveCount = 0;
        host.Editor.QuestionMoved += (_, question) =>
        {
            moved = question;
            moveCount++;
        };

        host.Editor.MoveQuestionUpCommand.Execute(first);
        Assert.That(moveCount, Is.EqualTo(0), "No-op move at top should not raise QuestionMoved");
        Assert.That(first.IsJustMoved, Is.False);
        Assert.That(second.IsJustMoved, Is.False);

        host.Editor.MoveQuestionDownCommand.Execute(first);
        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Second"));
        Assert.That(host.Editor.Questions[1].Prompt, Is.EqualTo("First"));
        Assert.That(second.DisplayNumber, Is.EqualTo(1));
        Assert.That(first.DisplayNumber, Is.EqualTo(2));
        Assert.That(moveCount, Is.EqualTo(1));
        Assert.That(moved, Is.SameAs(first));
        Assert.That(first.IsJustMoved, Is.True);
        Assert.That(second.IsJustMoved, Is.False);

        host.Editor.MoveQuestionDownCommand.Execute(first);
        Assert.That(moveCount, Is.EqualTo(1), "No-op move at bottom should not raise QuestionMoved");
        Assert.That(first.IsJustMoved, Is.True, "No-op should leave the flash flag unchanged");

        host.Editor.MoveQuestionDownCommand.Execute(second);
        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("First"));
        Assert.That(host.Editor.Questions[1].Prompt, Is.EqualTo("Second"));
        Assert.That(moveCount, Is.EqualTo(2));
        Assert.That(moved, Is.SameAs(second));
        Assert.That(second.IsJustMoved, Is.True);
        Assert.That(first.IsJustMoved, Is.False, "Flash should transfer to the newly moved question");

        host.Editor.RemoveQuestionCommand.Execute(second);
        Assert.That(host.Editor.Questions, Has.Count.EqualTo(1));
        Assert.That(host.Editor.Questions[0].DisplayNumber, Is.EqualTo(1));
        Assert.That(host.Editor.ToContent().Questions[0].Prompt, Is.EqualTo("First"));
    }

    [Test]
    public async Task MoveQuestion_ClearsJustMovedFlashAfterDelay()
    {
        var q1 = QuizContentFixtures.SingleChoiceQuestion("First");
        var q2 = QuizContentFixtures.SingleChoiceQuestion("Second");
        var content = new QuizContent(
            Guid.NewGuid(),
            "Two questions",
            "AAAA2B",
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt,
            [q1, q2]);

        using var host = new EditorTestHost(content);
        var first = host.Editor.Questions[0];

        host.Editor.MoveQuestionDownCommand.Execute(first);
        Assert.That(first.IsJustMoved, Is.True);

        await Task.Delay(900);

        Assert.That(first.IsJustMoved, Is.False);
    }

    [Test]
    public void CopyAndPasteQuestion_ClonesWithNewIds()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var source = host.Editor.Questions[0];

        Assert.That(host.Editor.PasteQuestionCommand.CanExecute(null), Is.False);

        host.Editor.CopyQuestionCommand.Execute(source);
        Assert.That(host.Workspace.HasCopiedQuestion, Is.True);
        Assert.That(host.Editor.PasteQuestionCommand.CanExecute(null), Is.True);

        host.Editor.PasteQuestionCommand.Execute(null);

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2));
        var pasted = host.Editor.Questions[1];
        Assert.That(pasted.Id, Is.Not.EqualTo(source.Id));
        Assert.That(pasted.Prompt, Is.EqualTo(source.Prompt));
        Assert.That(
            pasted.Choices.Select(c => c.Id),
            Is.Not.EquivalentTo(source.Choices.Select(c => c.Id)));
    }

    [Test]
    public void UndoRedo_AfterFlush_RestoresTitle()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(title: "Original"));

        host.Editor.Title = "Changed";
        host.Editor.FlushPendingHistoryCheckpoint();

        Assert.That(host.Editor.UndoCommand.CanExecute(null), Is.True);
        host.Editor.UndoCommand.Execute(null);
        Assert.That(host.Editor.Title, Is.EqualTo("Original"));

        Assert.That(host.Editor.RedoCommand.CanExecute(null), Is.True);
        host.Editor.RedoCommand.Execute(null);
        Assert.That(host.Editor.Title, Is.EqualTo("Changed"));
    }

    [Test]
    public void TimeLimit_MapsToContentWhenEnabled()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());

        host.Editor.OverrideTakingSettings = true;
        host.Editor.HasTimeLimit = true;
        host.Editor.TimeLimitMinutes = 40;

        Assert.That(host.Editor.IsTimeLimitInputEnabled, Is.True);
        Assert.That(host.Editor.ToContent().TimeLimitMinutes, Is.EqualTo(40));

        host.Editor.HasTimeLimit = false;
        Assert.That(host.Editor.ToContent().TimeLimitMinutes, Is.Null);
    }

    [Test]
    public void EffectiveTakingSettings_InheritFromShellWhenOverrideOff()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        host.Shell.ApplyTakingPreferences(new TakingPreferences(
            CollectStudentInfo: true,
            TimeLimitMinutes: 25,
            ForwardOnly: true));

        Assert.That(host.Editor.OverrideTakingSettings, Is.False);
        Assert.That(host.Editor.IsStudentInfoOverridden, Is.False);
        Assert.That(host.Editor.IsTimeLimitOverridden, Is.False);
        Assert.That(host.Editor.EffectiveCollectStudentInfo, Is.True);
        Assert.That(host.Editor.EffectiveStudentInfoText, Is.EqualTo("ФИО"));
        Assert.That(host.Editor.EffectiveStudentInfoSourceText, Is.EqualTo("все тесты"));
        Assert.That(
            host.Editor.EffectiveStudentInfoTooltip,
            Is.EqualTo("Сбор ФИО и результатов включён (все тесты)"));
        Assert.That(host.Editor.EffectiveHasTimeLimit, Is.True);
        Assert.That(host.Editor.EffectiveTimeLimitMinutes, Is.EqualTo(25));
        Assert.That(host.Editor.EffectiveTimeLimitText, Is.EqualTo("25 мин"));
        Assert.That(host.Editor.EffectiveTimeLimitSourceText, Is.EqualTo("все тесты"));
        Assert.That(
            host.Editor.EffectiveTimeLimitTooltip,
            Is.EqualTo("Ограничение времени: 25 мин (все тесты)"));

        host.Shell.ApplyTakingPreferences(new TakingPreferences(
            CollectStudentInfo: false,
            TimeLimitMinutes: null,
            ForwardOnly: true));

        Assert.That(host.Editor.EffectiveCollectStudentInfo, Is.False);
        Assert.That(host.Editor.EffectiveStudentInfoText, Is.EqualTo("Без ФИО"));
        Assert.That(host.Editor.EffectiveStudentInfoSourceText, Is.EqualTo("все тесты"));
        Assert.That(
            host.Editor.EffectiveStudentInfoTooltip,
            Is.EqualTo("Сбор ФИО и результатов выключен (все тесты)"));
        Assert.That(host.Editor.EffectiveHasTimeLimit, Is.False);
        Assert.That(host.Editor.EffectiveTimeLimitMinutes, Is.Null);
        Assert.That(host.Editor.EffectiveTimeLimitText, Is.EqualTo("Без лимита"));
        Assert.That(host.Editor.EffectiveTimeLimitSourceText, Is.EqualTo("все тесты"));
        Assert.That(
            host.Editor.EffectiveTimeLimitTooltip,
            Is.EqualTo("Без ограничения времени (все тесты)"));
    }

    [Test]
    public void EffectiveTakingSettings_UseQuizOverrideWhenEnabled()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        host.Shell.ApplyTakingPreferences(new TakingPreferences(
            CollectStudentInfo: true,
            TimeLimitMinutes: 30,
            ForwardOnly: true));

        host.Editor.OverrideTakingSettings = true;
        host.Editor.CollectStudentInfo = false;
        host.Editor.HasTimeLimit = true;
        host.Editor.TimeLimitMinutes = 12;

        Assert.That(host.Editor.IsStudentInfoOverridden, Is.True);
        Assert.That(host.Editor.IsTimeLimitOverridden, Is.True);
        Assert.That(host.Editor.EffectiveCollectStudentInfo, Is.False);
        Assert.That(host.Editor.EffectiveStudentInfoText, Is.EqualTo("Без ФИО"));
        Assert.That(host.Editor.EffectiveStudentInfoSourceText, Is.EqualTo("этот тест"));
        Assert.That(
            host.Editor.EffectiveStudentInfoTooltip,
            Is.EqualTo("Сбор ФИО и результатов выключен (этот тест)"));
        Assert.That(host.Editor.EffectiveHasTimeLimit, Is.True);
        Assert.That(host.Editor.EffectiveTimeLimitMinutes, Is.EqualTo(12));
        Assert.That(host.Editor.EffectiveTimeLimitText, Is.EqualTo("12 мин"));
        Assert.That(host.Editor.EffectiveTimeLimitSourceText, Is.EqualTo("этот тест"));
        Assert.That(
            host.Editor.EffectiveTimeLimitTooltip,
            Is.EqualTo("Ограничение времени: 12 мин (этот тест)"));

        host.Editor.HasTimeLimit = false;

        Assert.That(host.Editor.EffectiveHasTimeLimit, Is.False);
        Assert.That(host.Editor.EffectiveTimeLimitText, Is.EqualTo("Без лимита"));
        Assert.That(host.Editor.EffectiveTimeLimitSourceText, Is.EqualTo("этот тест"));
        Assert.That(
            host.Editor.EffectiveTimeLimitTooltip,
            Is.EqualTo("Без ограничения времени (этот тест)"));
    }

    [Test]
    public void EffectiveTakingSettings_NotifyWhenShellPreferencesChange()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var changed = new HashSet<string>();
        host.Editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is not null)
            {
                changed.Add(e.PropertyName);
            }
        };

        host.Shell.ApplyTakingPreferences(new TakingPreferences(
            CollectStudentInfo: true,
            TimeLimitMinutes: 40,
            ForwardOnly: false));

        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveCollectStudentInfo)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveStudentInfoText)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveStudentInfoSourceText)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveTimeLimitMinutes)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveHasTimeLimit)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveTimeLimitText)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveTimeLimitSourceText)));
        Assert.That(host.Editor.EffectiveCollectStudentInfo, Is.True);
        Assert.That(host.Editor.EffectiveTimeLimitMinutes, Is.EqualTo(40));
    }

    [Test]
    public void EffectiveTakingSettings_NotifyWhenQuizOverrideChanges()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        host.Shell.ApplyTakingPreferences(new TakingPreferences(
            CollectStudentInfo: false,
            TimeLimitMinutes: null,
            ForwardOnly: true));

        var changed = new HashSet<string>();
        host.Editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is not null)
            {
                changed.Add(e.PropertyName);
            }
        };

        host.Editor.OverrideTakingSettings = true;
        host.Editor.CollectStudentInfo = true;
        host.Editor.HasTimeLimit = true;
        host.Editor.TimeLimitMinutes = 18;

        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveCollectStudentInfo)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveStudentInfoText)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveStudentInfoSourceText)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.IsStudentInfoOverridden)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveTimeLimitMinutes)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveTimeLimitText)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.EffectiveTimeLimitSourceText)));
        Assert.That(changed, Does.Contain(nameof(QuizEditorViewModel.IsTimeLimitOverridden)));
        Assert.That(host.Editor.EffectiveCollectStudentInfo, Is.True);
        Assert.That(host.Editor.EffectiveTimeLimitMinutes, Is.EqualTo(18));
        Assert.That(host.Editor.EffectiveStudentInfoSourceText, Is.EqualTo("этот тест"));
        Assert.That(host.Editor.EffectiveTimeLimitSourceText, Is.EqualTo("этот тест"));
    }

    [Test]
    public void TimeLimitMinutes_WhenCleared_StaysNullAndDoesNotDirtyWhenRestoredToSame()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz() with
            {
                OverrideTakingSettings = true,
                TimeLimitMinutes = QuizLimits.DefaultTimeLimitMinutes
            });

        Assert.That(host.Editor.IsDirty, Is.False);

        host.Editor.TimeLimitMinutes = null;
        Assert.That(host.Editor.TimeLimitMinutes, Is.Null);
        Assert.That(host.Editor.IsDirty, Is.False);
        Assert.That(host.Editor.ToContent().TimeLimitMinutes, Is.EqualTo(QuizLimits.DefaultTimeLimitMinutes));

        host.Editor.TimeLimitMinutes = QuizLimits.DefaultTimeLimitMinutes;
        Assert.That(host.Editor.IsDirty, Is.False);
    }

    [Test]
    public void TimeLimitMinutes_WhenChanged_MarksDirty()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.SingleChoiceQuiz() with
            {
                OverrideTakingSettings = true,
                TimeLimitMinutes = 40
            });

        Assert.That(host.Editor.IsDirty, Is.False);

        host.Editor.TimeLimitMinutes = 25;

        Assert.That(host.Editor.IsDirty, Is.True);
        Assert.That(host.Editor.ToContent().TimeLimitMinutes, Is.EqualTo(25));
    }

    [Test]
    public void TakingSettingsOnly_DoesNotEnableUndo()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());

        host.Editor.OverrideTakingSettings = true;
        host.Editor.HasTimeLimit = true;
        host.Editor.TimeLimitMinutes = 45;
        host.Editor.FlushPendingHistoryCheckpoint();

        Assert.That(host.Editor.UndoCommand.CanExecute(null), Is.False);
        Assert.That(host.Editor.OverrideTakingSettings, Is.True);
        Assert.That(host.Editor.TimeLimitMinutes, Is.EqualTo(45));
    }

    [Test]
    public void Undo_DoesNotRevertTakingSettings()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(title: "Original"));

        host.Editor.Title = "Changed";
        host.Editor.FlushPendingHistoryCheckpoint();

        host.Editor.OverrideTakingSettings = true;
        host.Editor.CollectStudentInfo = false;
        host.Editor.HasTimeLimit = true;
        host.Editor.TimeLimitMinutes = 45;
        host.Editor.FlushPendingHistoryCheckpoint();

        host.Editor.UndoCommand.Execute(null);

        Assert.That(host.Editor.Title, Is.EqualTo("Original"));
        Assert.That(host.Editor.OverrideTakingSettings, Is.True);
        Assert.That(host.Editor.CollectStudentInfo, Is.False);
        Assert.That(host.Editor.HasTimeLimit, Is.True);
        Assert.That(host.Editor.TimeLimitMinutes, Is.EqualTo(45));
    }

    [Test]
    public async Task SaveQuietAsync_PersistsAndClearsDirty()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        host.Editor.Title = "Saved title";

        Assert.That(host.Editor.IsDirty, Is.True);

        await host.Editor.SaveQuietAsync();

        Assert.That(host.Editor.IsDirty, Is.False);
        Assert.That(host.QuizService.SaveCallCount, Is.GreaterThanOrEqualTo(1));
        Assert.That(host.QuizService.LastSaved!.Title, Is.EqualTo("Saved title"));
        Assert.That(host.Editor.SaveState, Is.EqualTo(SaveState.Saved));
    }

    [Test]
    public async Task SaveQuietAsync_WhenClean_DoesNotSave()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var savesBefore = host.QuizService.SaveCallCount;

        await host.Editor.SaveQuietAsync();

        Assert.That(host.QuizService.SaveCallCount, Is.EqualTo(savesBefore));
    }

    [Test]
    public void TabSwitchCommands_ToggleSelectedTab()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());

        Assert.That(host.Editor.IsQuestionsTabSelected, Is.True);
        Assert.That(host.Editor.IsResultsTabSelected, Is.False);

        host.Editor.SelectResultsTabCommand.Execute(null);
        Assert.That(host.Editor.IsQuestionsTabSelected, Is.False);
        Assert.That(host.Editor.IsResultsTabSelected, Is.True);
        Assert.That(host.Workspace.IsResultsTabSelected, Is.True);

        host.Editor.SelectQuestionsTabCommand.Execute(null);
        Assert.That(host.Editor.IsQuestionsTabSelected, Is.True);
        Assert.That(host.Editor.IsResultsTabSelected, Is.False);
    }

    [Test]
    public void QuestionsTabHeader_UpdatesWithQuestionCount()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());

        Assert.That(host.Editor.QuestionsTabHeader, Is.EqualTo("Вопросы"));

        host.Editor.AddQuestionCommand.Execute(null);
        Assert.That(host.Editor.QuestionsTabHeader, Is.EqualTo("Вопросы (1)"));

        host.Editor.AddQuestionCommand.Execute(null);
        Assert.That(host.Editor.QuestionsTabHeader, Is.EqualTo("Вопросы (2)"));

        host.Editor.RemoveQuestionCommand.Execute(host.Editor.Questions[0]);
        Assert.That(host.Editor.QuestionsTabHeader, Is.EqualTo("Вопросы (1)"));
    }

    [Test]
    public void AddQuestion_WhileOnResultsTab_SwitchesToQuestionsTab()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        host.Editor.SelectResultsTabCommand.Execute(null);
        Assert.That(host.Editor.IsResultsTabSelected, Is.True);

        host.Editor.AddQuestionCommand.Execute(null);

        Assert.That(host.Editor.IsQuestionsTabSelected, Is.True);
        Assert.That(host.Editor.IsResultsTabSelected, Is.False);
        Assert.That(host.Editor.Questions, Has.Count.EqualTo(1));
    }

    [Test]
    public void PasteQuestion_WhileOnResultsTab_SwitchesToQuestionsTab()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        host.Editor.CopyQuestionCommand.Execute(host.Editor.Questions[0]);
        host.Editor.SelectResultsTabCommand.Execute(null);
        Assert.That(host.Editor.IsResultsTabSelected, Is.True);

        host.Editor.PasteQuestionCommand.Execute(null);

        Assert.That(host.Editor.IsQuestionsTabSelected, Is.True);
        Assert.That(host.Editor.IsResultsTabSelected, Is.False);
        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2));
    }

    [Test]
    public void UndoRedo_WhileOnResultsTab_SwitchesToQuestionsTab()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(title: "Original"));
        host.Editor.Title = "Changed";
        host.Editor.FlushPendingHistoryCheckpoint();
        host.Editor.SelectResultsTabCommand.Execute(null);
        Assert.That(host.Editor.IsResultsTabSelected, Is.True);

        host.Editor.UndoCommand.Execute(null);
        Assert.That(host.Editor.Title, Is.EqualTo("Original"));
        Assert.That(host.Editor.IsQuestionsTabSelected, Is.True);

        host.Editor.SelectResultsTabCommand.Execute(null);
        host.Editor.RedoCommand.Execute(null);
        Assert.That(host.Editor.Title, Is.EqualTo("Changed"));
        Assert.That(host.Editor.IsQuestionsTabSelected, Is.True);
    }

    [Test]
    public void ReplacingSelectedEditor_DetachesPreviousFromWorkspaceTabChanges()
    {
        using var host = new EditorTestHost(QuizContentFixtures.EmptyQuiz());
        var first = host.Editor;
        var firstForwarded = 0;
        first.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(QuizEditorViewModel.IsResultsTabSelected)
                or nameof(QuizEditorViewModel.IsQuestionsTabSelected))
            {
                firstForwarded++;
            }
        };

        var second = new QuizEditorViewModel(host.Shell, host.Workspace, QuizContentFixtures.EmptyQuiz("Second"));
        var secondForwarded = 0;
        second.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(QuizEditorViewModel.IsResultsTabSelected)
                or nameof(QuizEditorViewModel.IsQuestionsTabSelected))
            {
                secondForwarded++;
            }
        };
        host.Workspace.AttachEditorForTests(second);

        host.Workspace.IsResultsTabSelected = true;

        Assert.That(firstForwarded, Is.EqualTo(0));
        Assert.That(secondForwarded, Is.GreaterThan(0));
        Assert.That(second.IsResultsTabSelected, Is.True);
    }

    [Test]
    public void Constructor_StartsWithIdleSaveState()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());

        Assert.That(host.Editor.SaveState, Is.EqualTo(SaveState.Idle));
        Assert.That(host.Editor.IsSaveStatusHidden, Is.True);
    }

    [Test]
    public void CopyQuestion_ShowsSuccessToast()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());

        host.Editor.CopyQuestionCommand.Execute(host.Editor.Questions[0]);

        Assert.That(host.Notifier.Successes.Single(), Is.EqualTo("Скопирован вопрос 1"));
    }

    [Test]
    public void RemoveQuestion_NotifiesWithUndoHint()
    {
        var content = new QuizContent(
            Guid.NewGuid(),
            "Two questions",
            "AAAA2B",
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt,
            [
                QuizContentFixtures.SingleChoiceQuestion("First"),
                QuizContentFixtures.SingleChoiceQuestion("Second"),
            ]);
        using var host = new EditorTestHost(content);

        host.Editor.RemoveQuestionCommand.Execute(host.Editor.Questions[1]);

        Assert.That(
            host.Notifier.Successes.Single(),
            Is.EqualTo("Вопрос 2 удалён — Ctrl+Z, чтобы отменить"));
        Assert.That(host.Editor.Questions, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task RemoveQuestion_WhenNotInList_DoesNotToastOrMarkEdited()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var orphan = host.Editor.Questions[0];
        host.Editor.RemoveQuestionCommand.Execute(orphan);
        host.Notifier.Clear();
        await host.Editor.SaveQuietAsync();
        Assert.That(host.Editor.IsDirty, Is.False);
        Assert.That(host.Editor.Questions, Is.Empty);

        host.Editor.RemoveQuestionCommand.Execute(orphan);

        Assert.That(host.Notifier.Successes, Is.Empty);
        Assert.That(host.Editor.IsDirty, Is.False);
        Assert.That(host.Editor.Questions, Is.Empty);
    }

    [Test]
    public void Undo_AfterRemoveQuestion_FlashesRestoredQuestion()
    {
        var firstContent = QuizContentFixtures.SingleChoiceQuestion("First");
        var secondContent = QuizContentFixtures.SingleChoiceQuestion("Second");
        var content = new QuizContent(
            Guid.NewGuid(),
            "Two questions",
            "AAAA2B",
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt,
            [firstContent, secondContent]);
        using var host = new EditorTestHost(content);
        QuestionEditorViewModel? restored = null;
        host.Editor.QuestionRestored += (_, question) => restored = question;

        host.Editor.RemoveQuestionCommand.Execute(host.Editor.Questions[1]);
        host.Editor.FlushPendingHistoryCheckpoint();
        host.Editor.UndoCommand.Execute(null);

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2));
        var restoredQuestion = host.Editor.Questions.Single(q => q.Id == secondContent.Id);
        Assert.That(restored, Is.SameAs(restoredQuestion));
        Assert.That(restoredQuestion.IsJustMoved, Is.True);
        Assert.That(
            host.Editor.Questions.Where(q => q.IsJustMoved),
            Is.EqualTo([restoredQuestion]));
    }

    [Test]
    public void Undo_TitleChange_DoesNotFlashAnyQuestion()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz(title: "Original"));
        var restoredCount = 0;
        host.Editor.QuestionRestored += (_, _) => restoredCount++;

        host.Editor.Title = "Changed";
        host.Editor.FlushPendingHistoryCheckpoint();
        host.Editor.UndoCommand.Execute(null);

        Assert.That(host.Editor.Title, Is.EqualTo("Original"));
        Assert.That(restoredCount, Is.EqualTo(0));
        Assert.That(host.Editor.Questions.All(q => !q.IsJustMoved), Is.True);
    }

    [Test]
    public async Task SaveQuietAsync_Failure_SetsFailedAndToastsOncePerRun()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        host.QuizService.FailNextSaveCount = 2;
        host.QuizService.SaveFailureMessage = "Диск недоступен";
        host.Editor.Title = "Dirty once";

        await Assert.ThatAsync(
            async () => await host.Editor.SaveQuietAsync(),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Editor.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Editor.SaveError, Is.EqualTo("Диск недоступен"));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        host.Editor.Title = "Dirty twice";
        await Assert.ThatAsync(
            async () => await host.Editor.SaveQuietAsync(),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Editor.SaveState, Is.EqualTo(SaveState.Failed));
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен"]));

        host.Editor.Title = "Dirty after recovery";
        await host.Editor.SaveQuietAsync();
        Assert.That(host.Editor.SaveState, Is.EqualTo(SaveState.Saved));

        host.QuizService.FailNextSaveCount = 1;
        host.Editor.Title = "Dirty again";
        await Assert.ThatAsync(
            async () => await host.Editor.SaveQuietAsync(),
            Throws.TypeOf<QuizSaveException>());
        Assert.That(host.Notifier.Errors.ToList(), Is.EqualTo(["Диск недоступен", "Диск недоступен"]));
    }
}
