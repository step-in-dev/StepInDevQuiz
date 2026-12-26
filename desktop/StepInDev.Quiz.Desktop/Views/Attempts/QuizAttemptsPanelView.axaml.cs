using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizAttemptsPanelView : UserControl
{
    private readonly AttemptDragDropHandler _dragDrop;
    private readonly AttemptPanelInteractionHelper _interaction;

    public QuizAttemptsPanelView()
    {
        InitializeComponent();
        _dragDrop = new AttemptDragDropHandler(this);
        _interaction = new AttemptPanelInteractionHelper(this, AttemptsList);
    }

    internal AttemptDragDropHandler DragDropHandler => _dragDrop;

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnAttemptRowTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control control && HasInteractiveAncestor(control))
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

    private void OnRowCheckBoxClick(object? sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { DataContext: QuizAttemptRowViewModel row }
            && DataContext is QuizAttemptsPanelViewModel panel)
        {
            panel.ToggleRowSelection(row, _interaction.ConsumeShiftHeld());
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnSelectAllCheckBoxClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is QuizAttemptsPanelViewModel panel)
        {
            panel.ToggleSelectAllCommand.Execute(null);
        }
    }

    private static bool HasInteractiveAncestor(Control control)
    {
        for (var visual = (Visual)control; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is Button or CheckBox)
            {
                return true;
            }
        }

        return false;
    }
}
