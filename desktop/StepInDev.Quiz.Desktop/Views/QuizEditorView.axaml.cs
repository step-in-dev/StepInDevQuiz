using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizEditorView : UserControl
{
    private QuizEditorViewModel? _subscribedEditor;

    public QuizEditorView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnQuestionFieldKeyDown(object? sender, KeyEventArgs e) =>
        QuestionFieldKeyboard.KeepArrowKeysInField(e);

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedEditor is not null)
        {
            _subscribedEditor.QuestionAdded -= OnQuestionAdded;
            _subscribedEditor.QuestionMoved -= OnQuestionMoved;
            _subscribedEditor = null;
        }

        if (DataContext is QuizEditorViewModel editor)
        {
            _subscribedEditor = editor;
            editor.QuestionAdded += OnQuestionAdded;
            editor.QuestionMoved += OnQuestionMoved;
        }
    }

    private void OnQuestionAdded(object? sender, EventArgs e)
    {
        // Loaded priority: questions tab may have just become visible again after add/paste from Results.
        Dispatcher.UIThread.Post(() => FocusNewPrompt(allowRetry: true), DispatcherPriority.Loaded);
    }

    private void OnQuestionMoved(object? sender, QuestionEditorViewModel question)
    {
        Dispatcher.UIThread.Post(() => RevealQuestionCard(question, allowRetry: true), DispatcherPriority.Loaded);
    }

    private void FocusNewPrompt(bool allowRetry)
    {
        var index = QuestionsList.ItemCount - 1;
        if (index < 0)
        {
            return;
        }

        var container = TryScrollToContainer(index, allowRetry, () => FocusNewPrompt(allowRetry: false));
        if (container is null)
        {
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

    private void RevealQuestionCard(QuestionEditorViewModel question, bool allowRetry)
    {
        if (DataContext is not QuizEditorViewModel editor)
        {
            return;
        }

        var index = editor.Questions.IndexOf(question);
        if (index < 0)
        {
            return;
        }

        var scrollViewer = QuestionsList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (scrollViewer is null)
        {
            return;
        }

        var container = TryScrollToContainer(index, allowRetry, () => RevealQuestionCard(question, allowRetry: false));
        if (container is null)
        {
            return;
        }

        var card = FindQuestionCard(container);
        if (card is null)
        {
            return;
        }

        // Pin, force layout (absorbs ScrollIntoView / anchoring drift), pin again — one painted settle.
        PinQuestionCardTop(card, scrollViewer);
        scrollViewer.UpdateLayout();

        container = QuestionsList.ContainerFromIndex(index);
        card = container is null ? null : FindQuestionCard(container);
        if (card is not null)
        {
            PinQuestionCardTop(card, scrollViewer);
        }
    }

    private static Border? FindQuestionCard(Control container) =>
        container.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("question-card"));

    private static void PinQuestionCardTop(Border card, ScrollViewer scrollViewer)
    {
        var topInViewport = card.TranslatePoint(new Point(0, 0), scrollViewer);
        if (topInViewport is null)
        {
            return;
        }

        var maxOffsetY = Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
        var targetY = Math.Clamp(scrollViewer.Offset.Y + topInViewport.Value.Y, 0, maxOffsetY);
        if (Math.Abs(scrollViewer.Offset.Y - targetY) < 0.5)
        {
            return;
        }

        scrollViewer.Offset = scrollViewer.Offset.WithY(targetY);
    }

    private Control? TryScrollToContainer(int index, bool allowRetry, Action retry)
    {
        var container = QuestionsList.ContainerFromIndex(index);
        if (container is not null)
        {
            return container;
        }

        // Materialize only when needed — unconditional ScrollIntoView after Move can overshoot
        // using index × averageHeight while realized positions are unstable.
        QuestionsList.ScrollIntoView(index);

        container = QuestionsList.ContainerFromIndex(index);
        if (container is not null)
        {
            return container;
        }

        // Container may not exist until after the first layout pass when switching tabs or reordering.
        if (allowRetry)
        {
            Dispatcher.UIThread.Post(retry, DispatcherPriority.Loaded);
        }

        return null;
    }
}
