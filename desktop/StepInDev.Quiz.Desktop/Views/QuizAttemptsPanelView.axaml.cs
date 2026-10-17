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

    private static void OnAttemptRowTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control control && control.FindAncestorOfType<Button>() is not null)
        {
            return;
        }

        if (sender is not Border { DataContext: QuizAttemptRowViewModel row } || !row.CanExpand)
        {
            return;
        }

        row.ToggleExpandedCommand.Execute(null);
    }
}
