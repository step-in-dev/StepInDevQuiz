using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class QuestionListStabilityTests
{
    [AvaloniaTest]
    public void IncrementalList_Attach_SeedsInitialBatchThenBackgroundCompletes()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var list = new IncrementalQuestionList();

        list.Attach(host.Editor.Questions);

        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));
        Assert.That(list.IsFullyLoaded, Is.False);
        AssertPrefix(list, host.Editor.Questions);

        Dispatcher.UIThread.RunJobs();

        Assert.That(list.IsFullyLoaded, Is.True);
        Assert.That(list.Items, Has.Count.EqualTo(25));
        AssertPrefix(list, host.Editor.Questions);
    }

    [AvaloniaTest]
    public void IncrementalList_Attach_CancelsPreviousBackgroundLoad()
    {
        using var firstHost = new EditorTestHost(
            QuizContentFixtures.ManyQuestionsQuiz(25, promptPrefix: "First"));
        using var secondHost = new EditorTestHost(
            QuizContentFixtures.ManyQuestionsQuiz(25, promptPrefix: "Second"));
        var list = new IncrementalQuestionList();
        list.Attach(firstHost.Editor.Questions);
        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));

        list.Attach(secondHost.Editor.Questions);

        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));
        Assert.That(list.Items[0], Is.SameAs(secondHost.Editor.Questions[0]));
        Dispatcher.UIThread.RunJobs();

        Assert.That(list.Items, Has.Count.EqualTo(25));
        Assert.That(list.Items[0], Is.SameAs(secondHost.Editor.Questions[0]));
        Assert.That(list.Items[24], Is.SameAs(secondHost.Editor.Questions[24]));
        Assert.That(list.Items, Does.Not.Contain(firstHost.Editor.Questions[0]));
    }

    [AvaloniaTest]
    public void IncrementalList_CollectionChanges_KeepRealizedPrefix()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(12));
        var list = new IncrementalQuestionList();
        list.Attach(host.Editor.Questions);
        var source = host.Editor.Questions;

        source.Insert(0, QuestionEditorViewModel.CreateNew(host.Editor));
        AssertPrefix(list, source);

        source.RemoveAt(2);
        AssertPrefix(list, source);

        source.RemoveAt(10);
        AssertPrefix(list, source);

        source.Move(0, 1);
        AssertPrefix(list, source);

        source.Move(1, 9);
        AssertPrefix(list, source);
        Assert.That(list.Items, Has.Count.EqualTo(10));

        source.Move(9, 2);
        AssertPrefix(list, source);

        source.Clear();
        Assert.That(list.Items, Is.Empty);
        Assert.That(list.IsFullyLoaded, Is.True);
    }

    [AvaloniaTest]
    public void IncrementalList_ClearThenAdd_FullyLoaded_StillCapsAtInitialBatch()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(12));
        var list = new IncrementalQuestionList();
        list.Attach(host.Editor.Questions);
        Dispatcher.UIThread.RunJobs();
        Assert.That(list.Items, Has.Count.EqualTo(12));

        RebuildQuestionsFromSnapshot(host);
        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));
        Assert.That(list.IsFullyLoaded, Is.False);
        AssertPrefix(list, host.Editor.Questions);

        Dispatcher.UIThread.RunJobs();
        Assert.That(list.Items, Has.Count.EqualTo(12));
        Assert.That(list.IsFullyLoaded, Is.True);
        AssertPrefix(list, host.Editor.Questions);
    }

    [AvaloniaTest]
    public void IncrementalList_ClearThenAdd_PartialPrefix_KeepsFloorThenBackgroundCompletes()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var list = new IncrementalQuestionList();
        list.Attach(host.Editor.Questions);
        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));

        RebuildQuestionsFromSnapshot(host);

        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));
        Assert.That(list.IsFullyLoaded, Is.False);
        AssertPrefix(list, host.Editor.Questions);

        Dispatcher.UIThread.RunJobs();
        Assert.That(list.Items, Has.Count.EqualTo(25));
        Assert.That(list.IsFullyLoaded, Is.True);
        AssertPrefix(list, host.Editor.Questions);
    }

    [AvaloniaTest]
    public void IncrementalList_FlushToDuringReplace_ClearsFloorSoLaterReplaceStaysCapped()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var list = new IncrementalQuestionList();
        list.Attach(host.Editor.Questions);
        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));

        RebuildQuestionsFromSnapshot(host);
        list.FlushTo(9);
        Assert.That(list.Items, Has.Count.EqualTo(9));
        AssertPrefix(list, host.Editor.Questions);

        RebuildQuestionsFromSnapshot(host);
        Assert.That(
            list.Items,
            Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize),
            "A later replace must not stay on a sticky floor and rebuild the whole quiz");
        Assert.That(list.IsFullyLoaded, Is.False);
        AssertPrefix(list, host.Editor.Questions);

        Dispatcher.UIThread.RunJobs();
        Assert.That(list.Items, Has.Count.EqualTo(25));
        AssertPrefix(list, host.Editor.Questions);
    }

    [AvaloniaTest]
    public void IncrementalList_Suspend_StopsBackgroundLoad_ResumeCompletes()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var list = new IncrementalQuestionList();
        list.Attach(host.Editor.Questions);
        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));

        list.Suspend();
        Dispatcher.UIThread.RunJobs();
        Assert.That(list.Items, Has.Count.EqualTo(IncrementalQuestionList.InitialBatchSize));
        Assert.That(list.IsFullyLoaded, Is.False);

        list.Resume();
        Dispatcher.UIThread.RunJobs();
        Assert.That(list.Items, Has.Count.EqualTo(25));
        Assert.That(list.IsFullyLoaded, Is.True);
        AssertPrefix(list, host.Editor.Questions);
    }

    [AvaloniaTest]
    public void ScrollOffScreenAndBack_KeepsPromptBoxFocus()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(12));
        var (_, questionsList, scrollViewer, window) = ShowEditor(host, height: 320);
        Dispatcher.UIThread.RunJobs();

        var prompt = FindPromptBox(questionsList, index: 0);
        prompt.Focus();
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));

        var maxY = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        Assert.That(maxY, Is.GreaterThan(50), "List should be tall enough to scroll the prompt off-screen");
        scrollViewer.Offset = new Vector(0, maxY);
        Dispatcher.UIThread.RunJobs();
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));

        scrollViewer.Offset = default;
        Dispatcher.UIThread.RunJobs();
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));
        Assert.That(window.IsVisible, Is.True);
    }

    [AvaloniaTest]
    public void LateImagePreview_AboveViewport_DoesNotShiftVisibleCard()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(8));
        var (_, questionsList, scrollViewer, _) = ShowEditor(host, height: 320);
        Dispatcher.UIThread.RunJobs();

        var pending = host.Editor.Questions[0];
        pending.ImageId = "pending-preview";
        Dispatcher.UIThread.RunJobs();
        Assert.That(pending.HasImage, Is.True);
        Assert.That(pending.ImagePreview, Is.Null);
        questionsList.UpdateLayout();

        var maxY = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        Assert.That(maxY, Is.GreaterThan(50));
        scrollViewer.Offset = new Vector(0, maxY);
        Dispatcher.UIThread.RunJobs();
        Assert.That(scrollViewer.Offset.Y, Is.GreaterThan(0));

        var visibleIndex = 6;
        var yBefore = QuestionListHelpers.FindQuestionCard(questionsList, visibleIndex)
            .TranslatePoint(new Point(0, 0), scrollViewer);
        Assert.That(yBefore, Is.Not.Null);

        using var preview = new WriteableBitmap(
            new PixelSize(96, 64),
            new Vector(96, 96));
        pending.ImagePreview = preview;
        Dispatcher.UIThread.RunJobs();

        var yAfter = QuestionListHelpers.FindQuestionCard(questionsList, visibleIndex)
            .TranslatePoint(new Point(0, 0), scrollViewer);
        Assert.That(yAfter, Is.Not.Null);
        Assert.That(yAfter!.Value.Y, Is.EqualTo(yBefore!.Value.Y).Within(8));
    }

    [AvaloniaTest]
    public void PasteLargePrompt_DoesNotJumpCardAndKeepsFocus()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(8));
        var (_, questionsList, scrollViewer, _) = ShowEditor(host, height: 900);
        Dispatcher.UIThread.RunJobs();

        var firstCardHeight = QuestionListHelpers.FindQuestionCard(questionsList, index: 0).Bounds.Height;
        Assert.That(firstCardHeight, Is.GreaterThan(20));
        scrollViewer.Offset = new Vector(0, Math.Min(firstCardHeight / 2, 80));
        Dispatcher.UIThread.RunJobs();
        Assert.That(scrollViewer.Offset.Y, Is.GreaterThan(0));

        var card = QuestionListHelpers.FindQuestionCard(questionsList, index: 1);
        var yBefore = card.TranslatePoint(new Point(0, 0), scrollViewer);
        var offsetBefore = scrollViewer.Offset;
        Assert.That(yBefore, Is.Not.Null);

        var prompt = FindPromptBox(questionsList, index: 1);
        prompt.Focus();
        prompt.CaretIndex = 0;
        prompt.SelectionStart = 0;
        prompt.SelectionEnd = 0;
        var large = string.Join("\n", Enumerable.Repeat("строка текста для проверки прокрутки", 40));
        SetClipboardText(prompt, large);
        prompt.Paste();
        UiPump.Until(
            () => host.Editor.Questions[1].Prompt.Contains("строка текста", StringComparison.Ordinal),
            TimeSpan.FromSeconds(2));

        Dispatcher.UIThread.RunJobs();
        var yAfter = QuestionListHelpers.FindQuestionCard(questionsList, index: 1)
            .TranslatePoint(new Point(0, 0), scrollViewer);
        Assert.That(yAfter, Is.Not.Null);
        Assert.That(yAfter!.Value.Y, Is.EqualTo(yBefore!.Value.Y).Within(8));
        Assert.That(scrollViewer.Offset.Y, Is.EqualTo(offsetBefore.Y).Within(8));
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));
    }

    [AvaloniaTest]
    public void RepeatedEnter_GrowingPromptPastMaxHeight_KeepsFocus()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var (_, questionsList, _, window) = ShowEditor(host);
        var prompt = FindPromptBox(questionsList, index: 0);
        prompt.Focus();
        prompt.CaretIndex = prompt.Text?.Length ?? 0;

        for (var i = 0; i < 40; i++)
        {
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.That(prompt.Bounds.Height, Is.EqualTo(400).Within(1));
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));
    }

    [AvaloniaTest]
    public void LargeQuiz_ShowMaterializesInitialBatch_ThenBackgroundCompletes()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (editor, questionsList, _, _) = ShowEditor(host, runJobs: false);

        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.InitialBatchSize));
        Dispatcher.UIThread.RunJobs();

        Assert.That(questionsList.ItemCount, Is.EqualTo(25));
        Assert.That(questionsList.ContainerFromIndex(24), Is.Not.Null);
        Assert.That(editor.DataContext, Is.SameAs(host.Editor));
    }

    [AvaloniaTest]
    public void LargeQuiz_TallWindow_DoesNotPrefetchUntilScrolled()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (_, questionsList, scrollViewer, window) = ShowEditor(host, height: 2000, runJobs: false);

        window.UpdateLayout();
        questionsList.UpdateLayout();
        Assert.That(scrollViewer.Offset.Y, Is.EqualTo(0));
        Assert.That(scrollViewer.Viewport.Height, Is.GreaterThan(100));
        Assert.That(
            scrollViewer.Extent.Height,
            Is.GreaterThan(0).And.LessThanOrEqualTo(scrollViewer.Viewport.Height * 2),
            "First batch must fit in two viewports so a false near-bottom prefetch would fire");
        Assert.That(
            questionsList.ItemCount,
            Is.EqualTo(IncrementalQuestionList.InitialBatchSize),
            "First layout in a tall window must not treat a short extent as near the bottom");
    }

    [AvaloniaTest]
    public void DataContextSwap_ResetsScrollAndCancelsPreviousBatches()
    {
        using var firstHost = new EditorTestHost(
            QuizContentFixtures.ManyQuestionsQuiz(25, promptPrefix: "First"));
        var secondContent = QuizContentFixtures.ManyQuestionsQuiz(25, promptPrefix: "Second");
        var secondEditor = new QuizEditorViewModel(firstHost.Shell, firstHost.Workspace, secondContent);
        var (editorView, questionsList, scrollViewer, _) = ShowEditor(firstHost);
        Dispatcher.UIThread.RunJobs();

        Assert.That(questionsList.ItemCount, Is.EqualTo(25));
        var maxY = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        scrollViewer.Offset = new Vector(0, maxY);
        Dispatcher.UIThread.RunJobs();
        Assert.That(scrollViewer.Offset.Y, Is.GreaterThan(0));

        editorView.DataContext = secondEditor;

        Assert.That(scrollViewer.Offset, Is.EqualTo(default(Vector)));
        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.InitialBatchSize));
        var realized = (System.Collections.IList)questionsList.ItemsSource!;
        Assert.That(((QuestionEditorViewModel)realized[0]!).Prompt, Does.StartWith("Second"));

        Dispatcher.UIThread.RunJobs();
        Assert.That(questionsList.ItemCount, Is.EqualTo(25));
        Assert.That(((QuestionEditorViewModel)realized[24]!).Prompt, Is.EqualTo("Second 25"));
        secondEditor.Detach();
    }

    [AvaloniaTest]
    public void AddQuestion_PastInitialBatch_FlushesAndFocusesPrompt()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(12));
        var (_, questionsList, _, _) = ShowEditor(host, runJobs: false);
        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.InitialBatchSize));

        host.Editor.AddQuestionCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(13));
        Assert.That(questionsList.ItemCount, Is.EqualTo(13));
        var addedPrompt = FindPromptBox(questionsList, index: 12);
        Assert.That(FocusedElement(addedPrompt), Is.SameAs(addedPrompt));
    }

    [AvaloniaTest]
    public void MoveQuestionUp_FromBeyondRealizedPrefix_PinsCardTop()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(12));
        var (_, questionsList, scrollViewer, _) = ShowEditor(host, height: 320, runJobs: false);
        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.InitialBatchSize));

        var target = host.Editor.Questions[8];
        host.Editor.MoveQuestionUpCommand.Execute(target);

        Assert.That(host.Editor.Questions.IndexOf(target), Is.EqualTo(7));
        Assert.That(questionsList.ItemCount, Is.EqualTo(8));
        Assert.That(questionsList.ItemCount, Is.LessThan(12));
        AssertCardTopPinned(questionsList, scrollViewer, index: 7);
        Assert.That(target.IsJustMoved, Is.True);
    }

    [AvaloniaTest]
    public void UndoInPlaceEdit_OnLargeQuiz_KeepsRealizedCountAndScrollOffset()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (_, questionsList, scrollViewer, _) = ShowEditor(host, height: 320);
        Dispatcher.UIThread.RunJobs();
        Assert.That(questionsList.ItemCount, Is.EqualTo(25));

        var prompt = FindPromptBox(questionsList, index: 0);
        prompt.Focus();
        prompt.CaretIndex = 3;
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));

        var maxY = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        Assert.That(maxY, Is.GreaterThan(100));
        scrollViewer.Offset = new Vector(0, maxY);
        var offsetBefore = scrollViewer.Offset;
        Assert.That(offsetBefore.Y, Is.GreaterThan(100));
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));

        host.Editor.FlushPendingHistoryCheckpoint();
        host.Editor.Questions[10].Prompt = "Отредактированный текст";
        host.Editor.FlushPendingHistoryCheckpoint();

        host.Editor.UndoCommand.Execute(null);

        Assert.That(
            questionsList.ItemCount,
            Is.EqualTo(IncrementalQuestionList.InitialBatchSize),
            "Undo must not rebuild every card on the calling stack");
        Assert.That(host.Editor.Questions[10].Prompt, Is.EqualTo("Question 11"));
        Dispatcher.UIThread.RunJobs();
        Assert.That(questionsList.ItemCount, Is.EqualTo(25));
        Assert.That(scrollViewer.Offset.Y, Is.EqualTo(offsetBefore.Y).Within(8));
        var promptAfterUndo = FindPromptBox(questionsList, index: 0);
        Assert.That(FocusedElement(promptAfterUndo), Is.SameAs(promptAfterUndo));
        Assert.That(promptAfterUndo.CaretIndex, Is.EqualTo(3));

        host.Editor.RedoCommand.Execute(null);
        Assert.That(
            questionsList.ItemCount,
            Is.EqualTo(IncrementalQuestionList.InitialBatchSize),
            "Redo must not rebuild every card on the calling stack");
        Assert.That(host.Editor.Questions[10].Prompt, Is.EqualTo("Отредактированный текст"));
        Dispatcher.UIThread.RunJobs();
        Assert.That(questionsList.ItemCount, Is.EqualTo(25));
        Assert.That(scrollViewer.Offset.Y, Is.EqualTo(offsetBefore.Y).Within(8));
    }

    [AvaloniaTest]
    public void UndoInPlaceEdit_OffscreenCaretBeyondPrefix_DoesNotBringPromptIntoView()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (_, questionsList, scrollViewer, _) = ShowEditor(host, height: 320);
        Dispatcher.UIThread.RunJobs();
        Assert.That(questionsList.ItemCount, Is.EqualTo(25));

        var prompt = FindPromptBox(questionsList, index: 12);
        prompt.Focus();
        prompt.CaretIndex = 3;
        Dispatcher.UIThread.RunJobs();
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));

        scrollViewer.Offset = default;
        var offsetBefore = scrollViewer.Offset;
        Assert.That(offsetBefore.Y, Is.EqualTo(0));
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));

        host.Editor.FlushPendingHistoryCheckpoint();
        host.Editor.Questions[10].Prompt = "Отредактированный текст";
        host.Editor.FlushPendingHistoryCheckpoint();

        host.Editor.UndoCommand.Execute(null);
        Assert.That(
            questionsList.ItemCount,
            Is.EqualTo(IncrementalQuestionList.InitialBatchSize),
            "Undo must not rebuild every card on the calling stack");

        Dispatcher.UIThread.RunJobs();
        Assert.That(host.Editor.Questions[10].Prompt, Is.EqualTo("Question 11"));
        Assert.That(scrollViewer.Offset.Y, Is.EqualTo(0).Within(8));
        var promptAfterUndo = FindPromptBox(questionsList, index: 12);
        Assert.That(FocusedElement(promptAfterUndo), Is.SameAs(promptAfterUndo));
        Assert.That(promptAfterUndo.CaretIndex, Is.EqualTo(3));
    }

    [AvaloniaTest]
    public void UndoDelete_PastInitialBatch_PinsCard_ThenInPlaceUndoRestoresOffset()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (_, questionsList, scrollViewer, _) = ShowEditor(host, height: 320, runJobs: false);
        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.InitialBatchSize));

        host.Editor.FlushPendingHistoryCheckpoint();
        var removed = host.Editor.Questions[8];
        host.Editor.RemoveQuestionCommand.Execute(removed);
        Assert.That(host.Editor.Questions, Has.Count.EqualTo(24));
        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.InitialBatchSize));

        host.Editor.UndoCommand.Execute(null);
        var restoredIndex = host.Editor.Questions.ToList().FindIndex(q => q.Id == removed.Id);
        Assert.That(restoredIndex, Is.EqualTo(8));
        Assert.That(questionsList.ItemCount, Is.GreaterThanOrEqualTo(9));
        Assert.That(questionsList.ItemCount, Is.LessThan(25), "Undo must not realize the whole quiz on the UI thread");
        AssertCardTopPinned(questionsList, scrollViewer, restoredIndex);
        Assert.That(host.Editor.Questions[restoredIndex].IsJustMoved, Is.True);

        var realizedAfterRestore = questionsList.ItemCount;
        var offsetAfterPin = scrollViewer.Offset;
        host.Editor.FlushPendingHistoryCheckpoint();
        host.Editor.Questions[restoredIndex].Prompt = "Отредактированный текст";
        host.Editor.FlushPendingHistoryCheckpoint();

        host.Editor.UndoCommand.Execute(null);
        Assert.That(
            questionsList.ItemCount,
            Is.EqualTo(IncrementalQuestionList.InitialBatchSize),
            "In-place undo must not rebuild every card on the calling stack");
        Assert.That(questionsList.ItemCount, Is.LessThan(realizedAfterRestore));
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.Editor.Questions[restoredIndex].Prompt, Is.EqualTo("Question 9"));
        Assert.That(scrollViewer.Offset.Y, Is.EqualTo(offsetAfterPin.Y).Within(8));
        Assert.That(questionsList.ItemCount, Is.EqualTo(25));
    }

    [AvaloniaTest]
    public void SwitchingQuestionType_SwapsTemplatesWithoutHiddenFields()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var (_, questionsList, _, _) = ShowEditor(host);
        var question = host.Editor.Questions[0];

        AssertSingleChoiceTemplate(questionsList);

        question.Type = QuestionType.MultipleChoice;
        Dispatcher.UIThread.RunJobs();
        AssertMultipleChoiceTemplate(questionsList);

        question.Type = QuestionType.Order;
        Dispatcher.UIThread.RunJobs();
        AssertOrderTemplate(questionsList);

        question.Type = QuestionType.Matching;
        Dispatcher.UIThread.RunJobs();
        AssertMatchingTemplate(questionsList);

        question.Type = QuestionType.OpenText;
        Dispatcher.UIThread.RunJobs();
        AssertOpenTextTemplate(questionsList);

        question.Type = QuestionType.Matching;
        Dispatcher.UIThread.RunJobs();
        AssertMatchingTemplate(questionsList);

        question.Type = QuestionType.Order;
        Dispatcher.UIThread.RunJobs();
        AssertOrderTemplate(questionsList);

        question.Type = QuestionType.MultipleChoice;
        Dispatcher.UIThread.RunJobs();
        AssertMultipleChoiceTemplate(questionsList);

        question.Type = QuestionType.SingleChoice;
        Dispatcher.UIThread.RunJobs();
        AssertSingleChoiceTemplate(questionsList);
    }

    private static void AssertSingleChoiceTemplate(ItemsControl questionsList)
    {
        var card = QuestionListHelpers.FindQuestionCard(questionsList, 0);
        Assert.That(card.GetVisualDescendants().OfType<RadioButton>().Any(), Is.True);
        Assert.That(card.GetVisualDescendants().OfType<CheckBox>().Any(), Is.False);
        Assert.That(FindMatchBoxes(card), Is.Empty);
        Assert.That(FindAcceptedAnswerBox(card), Is.Null);
        Assert.That(QuestionListHelpers.FindChoiceDropHost(questionsList, 0), Is.Not.Null);
    }

    private static void AssertMultipleChoiceTemplate(ItemsControl questionsList)
    {
        var card = QuestionListHelpers.FindQuestionCard(questionsList, 0);
        Assert.That(card.GetVisualDescendants().OfType<RadioButton>().Any(), Is.False);
        Assert.That(card.GetVisualDescendants().OfType<CheckBox>().Any(), Is.True);
        Assert.That(FindMatchBoxes(card), Is.Empty);
        Assert.That(FindAcceptedAnswerBox(card), Is.Null);
    }

    private static void AssertOrderTemplate(ItemsControl questionsList)
    {
        var card = QuestionListHelpers.FindQuestionCard(questionsList, 0);
        Assert.That(card.GetVisualDescendants().OfType<RadioButton>().Any(), Is.False);
        Assert.That(card.GetVisualDescendants().OfType<CheckBox>().Any(), Is.False);
        Assert.That(FindMatchBoxes(card), Is.Empty);
        Assert.That(FindAcceptedAnswerBox(card), Is.Null);
        Assert.That(QuestionListHelpers.FindChoiceSlots(questionsList, 0), Is.Not.Empty);
    }

    private static void AssertMatchingTemplate(ItemsControl questionsList)
    {
        var card = QuestionListHelpers.FindQuestionCard(questionsList, 0);
        Assert.That(card.GetVisualDescendants().OfType<RadioButton>().Any(), Is.False);
        Assert.That(card.GetVisualDescendants().OfType<CheckBox>().Any(), Is.False);
        Assert.That(FindMatchBoxes(card), Is.Not.Empty);
        Assert.That(FindAcceptedAnswerBox(card), Is.Null);
    }

    private static void AssertOpenTextTemplate(ItemsControl questionsList)
    {
        var card = QuestionListHelpers.FindQuestionCard(questionsList, 0);
        Assert.That(FindAcceptedAnswerBox(card), Is.Not.Null);
        Assert.That(FindMatchBoxes(card), Is.Empty);
        Assert.That(
            card.GetVisualDescendants().OfType<Border>().Any(border => border.Classes.Contains("choice-drop-host")),
            Is.False);
        Assert.That(card.GetVisualDescendants().OfType<RadioButton>().Any(), Is.False);
        Assert.That(card.GetVisualDescendants().OfType<CheckBox>().Any(), Is.False);
    }

    private static List<TextBox> FindMatchBoxes(Visual root) =>
        root.GetVisualDescendants()
            .OfType<TextBox>()
            .Where(box => box.PlaceholderText == "Значение")
            .ToList();

    private static TextBox? FindAcceptedAnswerBox(Visual root) =>
        root.GetVisualDescendants()
            .OfType<TextBox>()
            .FirstOrDefault(box => box.Name != "PromptBox" && box.PlaceholderText == "Верный ответ");

    private static void RebuildQuestionsFromSnapshot(EditorTestHost host)
    {
        var replacement = host.Editor.ToContent();
        host.Editor.Questions.Clear();
        foreach (var question in replacement.Questions)
        {
            host.Editor.Questions.Add(QuestionEditorViewModel.FromContent(host.Editor, question));
        }
    }

    private static void AssertPrefix(
        IncrementalQuestionList list,
        ObservableCollection<QuestionEditorViewModel> source)
    {
        Assert.That(list.Items, Has.Count.LessThanOrEqualTo(source.Count));
        for (var i = 0; i < list.Items.Count; i++)
        {
            Assert.That(list.Items[i], Is.SameAs(source[i]), $"Realized item {i} should match source");
        }
    }

    private static (QuizEditorView Editor, ItemsControl QuestionsList, ScrollViewer ScrollViewer, Window Window)
        ShowEditor(EditorTestHost host, double height = 720, bool runJobs = true)
    {
        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 720,
            Height = height,
            Content = editor,
        };
        window.Show();
        if (runJobs)
        {
            Dispatcher.UIThread.RunJobs();
        }

        var questionsList = editor.FindControl<ItemsControl>("QuestionsList")
            ?? throw new AssertionException("QuestionsList should be present");
        var scrollViewer = questionsList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault()
            ?? throw new AssertionException("QuestionsList ScrollViewer should be present");
        return (editor, questionsList, scrollViewer, window);
    }

    private static void AssertCardTopPinned(ItemsControl questionsList, ScrollViewer scrollViewer, int index)
    {
        var card = QuestionListHelpers.FindQuestionCard(questionsList, index);
        var topInViewport = card.TranslatePoint(new Point(0, 0), scrollViewer);
        Assert.That(topInViewport, Is.Not.Null);
        Assert.That(
            topInViewport!.Value.Y,
            Is.EqualTo(0).Within(8),
            "Top of the revealed question card should be pinned near the top of the list viewport");
    }

    private static TextBox FindPromptBox(ItemsControl questionsList, int index)
    {
        var card = QuestionListHelpers.FindQuestionCard(questionsList, index);
        var prompt = card.GetVisualDescendants()
            .OfType<TextBox>()
            .FirstOrDefault(box => box.Name == "PromptBox");
        Assert.That(prompt, Is.Not.Null, $"PromptBox should be present on question {index}");
        return prompt!;
    }

    private static object? FocusedElement(Visual visual) =>
        TopLevel.GetTopLevel(visual)?.FocusManager?.GetFocusedElement();

    private static void SetClipboardText(TextBox prompt, string text)
    {
        var clipboard = TopLevel.GetTopLevel(prompt)?.Clipboard;
        Assert.That(clipboard, Is.Not.Null, "Window clipboard should be available");
        clipboard!.SetTextAsync(text).GetAwaiter().GetResult();
        Dispatcher.UIThread.RunJobs();
    }
}
