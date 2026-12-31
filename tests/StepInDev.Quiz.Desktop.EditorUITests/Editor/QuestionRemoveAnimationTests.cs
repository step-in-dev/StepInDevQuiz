using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class QuestionRemoveAnimationTests
{
    private IDisposable? _fastAnimation;

    [SetUp]
    public void SpeedUpRemovalAnimation() =>
        _fastAnimation = QuestionRemovalAnimator.OverrideDurationsForTests(
            fadeOut: TimeSpan.FromMilliseconds(24),
            collapse: TimeSpan.FromMilliseconds(24));

    [TearDown]
    public void RestoreRemovalAnimation()
    {
        _fastAnimation?.Dispose();
        _fastAnimation = null;
    }
    [AvaloniaTest]
    public void DeleteClick_RemovesQuestionAfterAnimationAndResetsContainer()
    {
        using var host = new EditorTestHost(QuizContentFixtures.TwoQuestionsQuiz());
        var (editor, questionsList, _) = ShowEditor(host);
        var firstCard = QuestionListHelpers.FindQuestionCard(questionsList, index: 0);
        Assert.That(firstCard.Bounds.Height, Is.GreaterThan(0));

        var deleteButton = QuestionListHelpers.FindQuestionDeleteButton(questionsList, index: 0);
        deleteButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2), "Question stays until the animation finishes");

        UiPump.Until(() => host.Editor.Questions.Count == 1, TimeSpan.FromSeconds(2));

        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Second"));

        var remainingContainer = questionsList.ContainerFromIndex(0);
        Assert.That(remainingContainer, Is.Not.Null);
        var remainingCard = QuestionListHelpers.FindQuestionCard(questionsList, index: 0);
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
        using var host = new EditorTestHost(QuizContentFixtures.TwoQuestionsQuiz());
        var (_, questionsList, _) = ShowEditor(host);

        var deleteButton = QuestionListHelpers.FindQuestionDeleteButton(questionsList, index: 0);
        deleteButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        UiPump.For(TimeSpan.FromMilliseconds(12));
        deleteButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        UiPump.Until(() => host.Editor.Questions.Count == 1, TimeSpan.FromSeconds(2));

        Assert.That(host.Editor.Questions[0].Prompt, Is.EqualTo("Second"));
    }

    [AvaloniaTest]
    public void CtrlZ_AfterDelete_RestoresAndRevealsQuestion()
    {
        using var host = new EditorTestHost(QuizContentFixtures.TwoQuestionsQuiz());
        var (_, questionsList, window) = ShowEditor(host);
        var removedId = host.Editor.Questions[0].Id;

        QuestionListHelpers.FindQuestionDeleteButton(questionsList, index: 0)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        UiPump.Until(() => host.Editor.Questions.Count == 1, TimeSpan.FromSeconds(2));

        window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();

        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2));
        var restored = host.Editor.Questions.Single(q => q.Id == removedId);
        Assert.That(restored.IsJustMoved, Is.True);
        Assert.That(
            QuestionListHelpers.FindQuestionCard(questionsList, index: 0).Classes,
            Does.Contain("justMoved"));
    }

    [AvaloniaTest]
    public void Undo_WhileDeleteAnimating_CancelsRemoval()
    {
        using var host = new EditorTestHost(
            QuizContentFixtures.TwoQuestionsQuiz(title: "Original"));
        var (_, questionsList, _) = ShowEditor(host);
        host.Editor.Title = "Changed";
        host.Editor.FlushPendingHistoryCheckpoint();
        host.Notifier.Clear();

        QuestionListHelpers.FindQuestionDeleteButton(questionsList, index: 0)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2));

        host.Editor.UndoCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        UiPump.For(TimeSpan.FromMilliseconds(100));

        Assert.That(host.Editor.Title, Is.EqualTo("Original"));
        Assert.That(host.Editor.Questions, Has.Count.EqualTo(2));
        Assert.That(host.Notifier.Successes, Is.Empty);
        Assert.That(
            QuestionListHelpers.FindQuestionCard(questionsList, index: 0).Opacity,
            Is.EqualTo(1.0));
    }

    [AvaloniaTest]
    public void DataContextSwap_WhileDeleteAnimating_DoesNotRemoveFromOldEditor()
    {
        using var host = new EditorTestHost(QuizContentFixtures.TwoQuestionsQuiz());
        var (editorView, questionsList, _) = ShowEditor(host);
        var oldEditor = host.Editor;
        host.Notifier.Clear();

        QuestionListHelpers.FindQuestionDeleteButton(questionsList, index: 0)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.That(oldEditor.Questions, Has.Count.EqualTo(2));

        var replacement = new QuizEditorViewModel(host.Shell, host.Workspace, host.Seed);
        editorView.DataContext = replacement;
        Dispatcher.UIThread.RunJobs();
        UiPump.For(TimeSpan.FromMilliseconds(100));

        Assert.That(oldEditor.Questions, Has.Count.EqualTo(2));
        Assert.That(host.Notifier.Successes, Is.Empty);
        replacement.Detach();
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
}
