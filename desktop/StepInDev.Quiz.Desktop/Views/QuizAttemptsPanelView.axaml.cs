using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizAttemptsPanelView : UserControl
{
    public QuizAttemptsPanelView()
    {
        InitializeComponent();
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnAttemptRowTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control control && control.FindAncestorOfType<Button>() is not null)
        {
            return;
        }

        if (sender is not Border { DataContext: QuizAttemptRowViewModel row } || !row.CanViewAnswers)
        {
            return;
        }

        if (DataContext is QuizAttemptsPanelViewModel panel)
        {
            panel.OpenAnswersCommand.Execute(row);
        }
    }
}
