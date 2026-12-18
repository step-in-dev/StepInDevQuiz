using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Focuses the new prompt and pins a question card into view after add/move/restore.
/// </summary>
internal sealed class QuestionListNavigator
{
    private readonly ItemsControl _questionsList;
    private readonly Func<object?> _getDataContext;
    private readonly IncrementalQuestionList _incrementalQuestions;

    public QuestionListNavigator(
        ItemsControl questionsList,
        Func<object?> getDataContext,
        IncrementalQuestionList incrementalQuestions)
    {
        _questionsList = questionsList;
        _getDataContext = getDataContext;
        _incrementalQuestions = incrementalQuestions;
    }

    public void OnQuestionAdded()
    {
        _incrementalQuestions.FlushAll();
        _questionsList.UpdateLayout();
        // Loaded priority: questions tab may have just become visible again after add/paste from Results.
        Dispatcher.UIThread.Post(() => FocusNewPrompt(allowRetry: true), DispatcherPriority.Loaded);
    }

    public void RevealAfterLayout(QuestionEditorViewModel question, bool flushAll = false)
    {
        if (flushAll)
        {
            _incrementalQuestions.FlushAll();
        }
        else if (_getDataContext() is QuizEditorViewModel editor)
        {
            var index = editor.Questions.IndexOf(question);
            if (index >= 0)
            {
                _incrementalQuestions.FlushTo(index + 1);
            }
        }

        // Settle before the first paint — a Loaded post would run after the reordered list
        // is already laid out and painted at the old scroll offset.
        _questionsList.UpdateLayout();
        RevealQuestionCard(question);
        if (flushAll)
        {
            // Generate from «Результаты» makes the questions tab visible in the same turn;
            // containers may still be null until Loaded, as with add/paste.
            Dispatcher.UIThread.Post(() => RevealQuestionCard(question), DispatcherPriority.Loaded);
        }
    }

    private void FocusNewPrompt(bool allowRetry)
    {
        var index = _questionsList.ItemCount - 1;
        if (index < 0)
        {
            return;
        }

        var container = TryGetContainer(index);
        if (container is null)
        {
            // Container may not exist until after the first layout pass when switching tabs.
            if (allowRetry)
            {
                Dispatcher.UIThread.Post(() => FocusNewPrompt(allowRetry: false), DispatcherPriority.Loaded);
            }

            return;
        }

        var prompt = container.GetVisualDescendants()
            .OfType<TextBox>()
            .FirstOrDefault(box => box.Name == "PromptBox");
        if (prompt is null)
        {
            return;
        }

        prompt.BringIntoView();
        prompt.Focus();
    }

    private void RevealQuestionCard(QuestionEditorViewModel question)
    {
        if (_getDataContext() is not QuizEditorViewModel editor)
        {
            return;
        }

        var index = editor.Questions.IndexOf(question);
        if (index < 0)
        {
            return;
        }

        var scrollViewer = _questionsList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (scrollViewer is null)
        {
            return;
        }

        var container = TryGetContainer(index);
        if (container is null)
        {
            return;
        }

        var card = QuestionCardVisuals.Find(container);
        if (card is not null && PinQuestionCardTop(card, scrollViewer))
        {
            scrollViewer.UpdateLayout();
        }
    }

    /// <returns>True when the scroll offset changed and another layout pass may be needed.</returns>
    private static bool PinQuestionCardTop(Border card, ScrollViewer scrollViewer)
    {
        var topInViewport = card.TranslatePoint(new Point(0, 0), scrollViewer);
        if (topInViewport is null)
        {
            return false;
        }

        var maxOffsetY = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        var targetY = Math.Clamp(scrollViewer.Offset.Y + topInViewport.Value.Y, 0, maxOffsetY);
        if (Math.Abs(scrollViewer.Offset.Y - targetY) < 0.5)
        {
            return false;
        }

        scrollViewer.Offset = scrollViewer.Offset.WithY(targetY);
        return true;
    }

    private Control? TryGetContainer(int index)
    {
        var container = _questionsList.ContainerFromIndex(index);
        if (container is not null)
        {
            return container;
        }

        _questionsList.UpdateLayout();
        return _questionsList.ContainerFromIndex(index);
    }
}
