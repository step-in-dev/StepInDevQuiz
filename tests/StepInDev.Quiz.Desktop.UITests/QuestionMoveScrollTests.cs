using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class QuestionMoveScrollTests
{
    [AvaloniaTest]
    public void MoveQuestionDown_ScrollsMovedCardTopIntoView()
    {
        using var host = new EditorTestHost(TwoTallQuestionsQuiz());
        var (questionsList, scrollViewer) = ShowEditor(host);

        var first = host.Editor.Questions[0];
        host.Editor.MoveQuestionDownCommand.Execute(first);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.Questions.IndexOf(first), Is.EqualTo(1));
        Assert.That(first.IsJustMoved, Is.True);
        AssertCardTopPinned(questionsList, scrollViewer, index: 1);
        AssertCardJustMoved(questionsList, index: 1);
    }

    [AvaloniaTest]
    public void MoveQuestionUp_ScrollsMovedCardTopIntoView()
    {
        using var host = new EditorTestHost(TwoTallQuestionsQuiz());
        var (questionsList, scrollViewer) = ShowEditor(host);

        // Start scrolled to the last card so moving it up requires a reveal.
        questionsList.ScrollIntoView(1);
        Dispatcher.UIThread.RunJobs();

        var last = host.Editor.Questions[1];
        host.Editor.MoveQuestionUpCommand.Execute(last);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.Questions.IndexOf(last), Is.EqualTo(0));
        Assert.That(last.IsJustMoved, Is.True);
        AssertCardTopPinned(questionsList, scrollViewer, index: 0);
        AssertCardJustMoved(questionsList, index: 0);
    }

    private static (ItemsControl QuestionsList, ScrollViewer ScrollViewer) ShowEditor(EditorTestHost host)
    {
        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 720,
            Height = 320,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var questionsList = editor.FindControl<ItemsControl>("QuestionsList")
            ?? throw new AssertionException("QuestionsList should be present");
        var scrollViewer = questionsList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault()
            ?? throw new AssertionException("QuestionsList ScrollViewer should be present");

        return (questionsList, scrollViewer);
    }

    private static void AssertCardTopPinned(ItemsControl questionsList, ScrollViewer scrollViewer, int index)
    {
        var card = FindQuestionCard(questionsList, index);
        var topInViewport = card.TranslatePoint(new Point(0, 0), scrollViewer);
        Assert.That(topInViewport, Is.Not.Null);
        Assert.That(
            topInViewport!.Value.Y,
            Is.EqualTo(0).Within(8),
            "Top of the moved question card should be pinned near the top of the list viewport");
    }

    private static void AssertCardJustMoved(ItemsControl questionsList, int index)
    {
        var card = FindQuestionCard(questionsList, index);
        Assert.That(
            card.Classes,
            Does.Contain("justMoved"),
            "Moved question card should show the justMoved highlight class");
    }

    private static Border FindQuestionCard(ItemsControl questionsList, int index)
    {
        var container = questionsList.ContainerFromIndex(index);
        Assert.That(container, Is.Not.Null, "Moved question container should be materialized");

        var card = container!.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("question-card"));
        Assert.That(card, Is.Not.Null, "Moved question card should be present");
        return card!;
    }

    private static QuizDraft TwoTallQuestionsQuiz()
    {
        return new QuizDraft(
            Guid.NewGuid(),
            "Tall questions",
            "AAAA2B",
            QuizDraftFixtures.CreatedAt,
            QuizDraftFixtures.CreatedAt,
            [TallQuestion("First tall question"), TallQuestion("Second tall question")]);
    }

    private static QuestionDraft TallQuestion(string prompt)
    {
        var choices = Enumerable.Range(0, 12)
            .Select(i => new ChoiceDraft(Guid.NewGuid(), $"Вариант {i + 1} — длинный текст для высоты карточки", i == 0))
            .ToArray();

        return new QuestionDraft(
            Guid.NewGuid(),
            prompt + "\n" + string.Join("\n", Enumerable.Repeat("строка текста вопроса", 8)),
            QuestionType.SingleChoice,
            string.Empty,
            choices);
    }
}
