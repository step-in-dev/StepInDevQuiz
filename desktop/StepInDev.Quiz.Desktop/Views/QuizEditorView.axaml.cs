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

        var container = TryScrollToContainer(index, allowRetry, () => RevealQuestionCard(question, allowRetry: false));
        if (container is null)
        {
            return;
        }

        var card = container.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("question-card"));
        if (card is null)
        {
            return;
        }

        // Pin the top of a tall card into view (ScrollIntoView alone may leave another slice visible).
        var width = card.Bounds.Width > 0 ? card.Bounds.Width : 1;
        card.BringIntoView(new Rect(0, 0, width, 1));
    }

    private Control? TryScrollToContainer(int index, bool allowRetry, Action retry)
    {
        QuestionsList.ScrollIntoView(index);

        var container = QuestionsList.ContainerFromIndex(index);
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
