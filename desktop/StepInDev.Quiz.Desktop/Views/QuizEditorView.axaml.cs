using Avalonia.Controls;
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
        Dispatcher.UIThread.Post(ScrollToNewQuestion, DispatcherPriority.Loaded);
    }

    private void ScrollToNewQuestion()
    {
        if (DataContext is not QuizEditorViewModel editor || editor.Questions.Count == 0)
        {
            return;
        }

        var question = editor.Questions[^1];
        QuestionsList.ScrollIntoView(question);
        QuestionsList.SelectedItem = question;
        Dispatcher.UIThread.Post(FocusNewPrompt, DispatcherPriority.Loaded);
    }

    private void FocusNewPrompt()
    {
        var index = QuestionsList.ItemCount - 1;
        if (index < 0)
        {
            return;
        }

        var container = QuestionsList.ContainerFromIndex(index);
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
}
