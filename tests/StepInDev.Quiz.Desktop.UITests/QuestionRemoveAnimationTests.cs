using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class QuestionRemoveAnimationTests
{
    [AvaloniaTest]
    public void DeleteClick_RemovesQuestionAfterAnimationAndResetsContainer()
    {
        using var host = new EditorTestHost(TwoQuestionsQuiz());
        var (editor, questionsList, _) = ShowEditor(host);
        var firstCard = FindQuestionCard(questionsList, index: 0);
        Assert.That(firstCard.Bounds.Height, Is.GreaterThan(0));

        var deleteButton = FindQuestionDeleteButton(questionsList, index: 0);
        deleteButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2), "Question stays until the animation finishes");

        UiPump.Until(() => host.Editor.Questions.Count == 1, TimeSpan.FromSeconds(2));

        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Second"));

        var remainingContainer = questionsList.ContainerFromIndex(0);
        Assert.That(remainingContainer, Is.Not.Null);
        var remainingCard = FindQuestionCard(questionsList, index: 0);
        Assert.That(remainingCard.Opacity, Is.EqualTo(1.0));
        Assert.That(
            double.IsPositiveInfinity(remainingContainer!.MaxHeight),
            Is.True,
            "Recycled container must not keep a collapsed MaxHeight");
        Assert.That(remainingCard.Bounds.Height, Is.GreaterThan(0));
        Assert.That(editor.IsFocused, Is.True);
    }

    [AvaloniaTest]
    public void DeleteClick_WhileAnimating_DoesNotRemoveTwice()
    {
        using var host = new EditorTestHost(TwoQuestionsQuiz());
        var (_, questionsList, _) = ShowEditor(host);

        var deleteButton = FindQuestionDeleteButton(questionsList, index: 0);
        deleteButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        UiPump.For(TimeSpan.FromMilliseconds(40));
        deleteButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        UiPump.Until(() => host.Editor.Questions.Count == 1, TimeSpan.FromSeconds(2));

        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Second"));
    }

    [AvaloniaTest]
    public void CtrlZ_AfterDelete_RestoresAndRevealsQuestion()
    {
        using var host = new EditorTestHost(TwoQuestionsQuiz());
        var (_, questionsList, window) = ShowEditor(host);
        var removedId = host.Editor.Questions[0].Id;

        FindQuestionDeleteButton(questionsList, index: 0)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        UiPump.Until(() => host.Editor.Questions.Count == 1, TimeSpan.FromSeconds(2));

        window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2));
        var restored = host.Editor.Questions.Single(q => q.Id == removedId);
        Assert.That(restored.IsJustMoved, Is.True);
        AssertCardJustMoved(questionsList, index: 0);
    }

    private static (QuizEditorView Editor, ItemsControl QuestionsList, Window Window) ShowEditor(
        EditorTestHost host)
    {
        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 720,
            Height = 640,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var questionsList = editor.FindControl<ItemsControl>("QuestionsList")
            ?? throw new AssertionException("QuestionsList should be present");

        return (editor, questionsList, window);
    }

    private static Button FindQuestionDeleteButton(ItemsControl questionsList, int index)
    {
        var card = FindQuestionCard(questionsList, index);
        var deleteButton = card.GetVisualDescendants()
            .OfType<Button>()
            .FirstOrDefault(button => Equals(ToolTip.GetTip(button), "Удалить"));
        Assert.That(deleteButton, Is.Not.Null, "Question delete button should be present");
        return deleteButton!;
    }

    private static Border FindQuestionCard(ItemsControl questionsList, int index)
    {
        var container = questionsList.ContainerFromIndex(index);
        Assert.That(container, Is.Not.Null, "Question container should be materialized");

        var card = container!.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("question-card"));
        Assert.That(card, Is.Not.Null, "Question card should be present");
        return card!;
    }

    private static void AssertCardJustMoved(ItemsControl questionsList, int index)
    {
        var card = FindQuestionCard(questionsList, index);
        Assert.That(
            card.Classes,
            Does.Contain("justMoved"),
            "Restored question card should show the justMoved highlight class");
    }

    private static QuizContent TwoQuestionsQuiz()
    {
        return new QuizContent(
            Guid.NewGuid(),
            "Two questions",
            "AAAA2B",
            QuizContentFixtures.CreatedAt,
            QuizContentFixtures.CreatedAt,
            [
                SingleChoiceQuestion("First"),
                SingleChoiceQuestion("Second"),
            ]);
    }

    private static QuestionContent SingleChoiceQuestion(string prompt)
    {
        return new QuestionContent(
            Guid.NewGuid(),
            prompt,
            QuestionType.SingleChoice,
            string.Empty,
            [
                new ChoiceContent(Guid.NewGuid(), "A", true),
                new ChoiceContent(Guid.NewGuid(), "B", false),
            ]);
    }
}
