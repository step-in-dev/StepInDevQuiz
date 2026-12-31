using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Desktop.UITests.Support.QuestionListHelpers;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class QuestionListStabilityTests
{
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
    public void LargeQuiz_ShowMaterializesInitialBatch_ThenBackgroundPreloadsUpToLimit()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (editor, questionsList, _, _) = ShowEditor(host, runJobs: false);

        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.InitialBatchSize));
        Dispatcher.UIThread.RunJobs();

        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.BackgroundPreloadLimit));
        Assert.That(questionsList.ContainerFromIndex(IncrementalQuestionList.BackgroundPreloadLimit - 1), Is.Not.Null);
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
        editorView.FlushAllQuestionsForTests();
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
        Assert.That(questionsList.ItemCount, Is.EqualTo(IncrementalQuestionList.BackgroundPreloadLimit));
        Assert.That(((QuestionEditorViewModel)realized[5]!).Prompt, Is.EqualTo("Second 6"));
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
        var (editor, questionsList, scrollViewer, _) = ShowEditor(host, height: 320);
        editor.FlushAllQuestionsForTests();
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

        Assert.That(questionsList.ItemCount, Is.EqualTo(25), "In-place undo must not tear down realized cards");
        Assert.That(host.Editor.Questions[10].Prompt, Is.EqualTo("Question 11"));
        Assert.That(scrollViewer.Offset, Is.EqualTo(offsetBefore));
        Assert.That(FindPromptBox(questionsList, index: 0), Is.SameAs(prompt));
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));
        Assert.That(prompt.CaretIndex, Is.EqualTo(3));

        host.Editor.RedoCommand.Execute(null);
        Assert.That(questionsList.ItemCount, Is.EqualTo(25), "In-place redo must not tear down realized cards");
        Assert.That(host.Editor.Questions[10].Prompt, Is.EqualTo("Отредактированный текст"));
        Assert.That(scrollViewer.Offset, Is.EqualTo(offsetBefore));
        Assert.That(FindPromptBox(questionsList, index: 0), Is.SameAs(prompt));
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));
        Assert.That(prompt.CaretIndex, Is.EqualTo(3));
    }

    [AvaloniaTest]
    public void UndoInPlaceEdit_OffscreenCaretBeyondPrefix_DoesNotBringPromptIntoView()
    {
        using var host = new EditorTestHost(QuizContentFixtures.ManyQuestionsQuiz(25));
        var (editor, questionsList, scrollViewer, _) = ShowEditor(host, height: 320);
        editor.FlushAllQuestionsForTests();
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

        Assert.That(questionsList.ItemCount, Is.EqualTo(25), "In-place undo must not tear down realized cards");
        Assert.That(host.Editor.Questions[10].Prompt, Is.EqualTo("Question 11"));
        Assert.That(scrollViewer.Offset, Is.EqualTo(offsetBefore));
        Assert.That(FindPromptBox(questionsList, index: 12), Is.SameAs(prompt));
        Assert.That(FocusedElement(prompt), Is.SameAs(prompt));
        Assert.That(prompt.CaretIndex, Is.EqualTo(3));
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
        Assert.That(questionsList.ItemCount, Is.EqualTo(realizedAfterRestore), "In-place undo must not tear down realized cards");
        Assert.That(host.Editor.Questions[restoredIndex].Prompt, Is.EqualTo("Question 9"));
        Assert.That(scrollViewer.Offset, Is.EqualTo(offsetAfterPin));
    }

    [AvaloniaTest]
    public void UndoInPlaceEdit_SameImageId_KeepsImagePreviewInstance()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var (_, _, _, _) = ShowEditor(host);
        var question = host.Editor.Questions[0];
        var imageId = new string('d', 64);
        question.ImageId = imageId;
        var preview = new WriteableBitmap(new PixelSize(8, 8), new Vector(96, 96));
        question.ImagePreview = preview;
        host.Editor.FlushPendingHistoryCheckpoint();
        question.Prompt = "Отредактированный текст";
        host.Editor.FlushPendingHistoryCheckpoint();

        host.Editor.UndoCommand.Execute(null);

        Assert.That(host.Editor.Questions[0], Is.SameAs(question));
        Assert.That(question.ImageId, Is.EqualTo(imageId));
        Assert.That(question.ImagePreview, Is.SameAs(preview));
        Assert.That(question.Prompt, Is.EqualTo("Pick one"));
    }

    [AvaloniaTest]
    public void UndoInPlaceEdit_OnChoiceTextBox_KeepsFocusAndCaret()
    {
        using var host = new EditorTestHost(QuizContentFixtures.SingleChoiceQuiz());
        var (_, questionsList, scrollViewer, _) = ShowEditor(host);

        var choiceBox = FindChoiceTextBox(questionsList, questionIndex: 0, choiceIndex: 0);
        choiceBox.Focus();
        choiceBox.CaretIndex = 1;
        Assert.That(FocusedElement(choiceBox), Is.SameAs(choiceBox));
        var offsetBefore = scrollViewer.Offset;

        host.Editor.FlushPendingHistoryCheckpoint();
        host.Editor.Questions[0].Choices[0].Text = "Изменено";
        host.Editor.FlushPendingHistoryCheckpoint();

        host.Editor.UndoCommand.Execute(null);

        Assert.That(host.Editor.Questions[0].Choices[0].Text, Is.EqualTo("A"));
        Assert.That(questionsList.ItemCount, Is.EqualTo(1));
        Assert.That(FindChoiceTextBox(questionsList, questionIndex: 0, choiceIndex: 0), Is.SameAs(choiceBox));
        Assert.That(FocusedElement(choiceBox), Is.SameAs(choiceBox));
        Assert.That(choiceBox.CaretIndex, Is.EqualTo(1));
        Assert.That(scrollViewer.Offset, Is.EqualTo(offsetBefore));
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
        Assert.That(card.GetVisualDescendants().OfType<CheckBox>().Any(box => box.Content is null), Is.False);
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

    private static TextBox FindChoiceTextBox(ItemsControl questionsList, int questionIndex, int choiceIndex)
    {
        var slots = QuestionListHelpers.FindChoiceSlots(questionsList, questionIndex);
        Assert.That(slots, Has.Count.GreaterThan(choiceIndex), "Choice slot should be present");
        var box = slots[choiceIndex].GetVisualDescendants()
            .OfType<TextBox>()
            .FirstOrDefault(textBox => textBox.PlaceholderText == "Текст варианта");
        Assert.That(box, Is.Not.Null, $"Choice TextBox should be present at index {choiceIndex}");
        return box!;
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
