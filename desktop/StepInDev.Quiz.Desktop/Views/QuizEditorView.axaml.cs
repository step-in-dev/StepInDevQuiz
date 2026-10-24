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
            _subscribedEditor = null;
        }

        if (DataContext is QuizEditorViewModel editor)
        {
            _subscribedEditor = editor;
            editor.QuestionAdded += OnQuestionAdded;
        }
    }

    private void OnQuestionAdded(object? sender, EventArgs e)
    {
        // Loaded priority: questions tab may have just become visible again after add/paste from Results.
        Dispatcher.UIThread.Post(() => FocusNewPrompt(allowRetry: true), DispatcherPriority.Loaded);
    }

    private void FocusNewPrompt(bool allowRetry)
    {
        var index = QuestionsList.ItemCount - 1;
        if (index < 0)
        {
            return;
        }

        QuestionsList.ScrollIntoView(index);

        var container = QuestionsList.ContainerFromIndex(index);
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
}
