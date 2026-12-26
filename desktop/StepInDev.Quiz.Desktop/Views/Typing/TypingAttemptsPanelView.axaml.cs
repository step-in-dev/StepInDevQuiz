using Avalonia.Controls;
using Avalonia.Interactivity;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class TypingAttemptsPanelView : UserControl
{
    private readonly AttemptDragDropHandler _dragDrop;
    private readonly AttemptPanelInteractionHelper _interaction;

    public TypingAttemptsPanelView()
    {
        InitializeComponent();
        _dragDrop = new AttemptDragDropHandler(this);
        _interaction = new AttemptPanelInteractionHelper(this, AttemptsList);
    }

    internal AttemptDragDropHandler DragDropHandler => _dragDrop;

    private void OnRowCheckBoxClick(object? sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { DataContext: TypingAttemptRowViewModel row }
            && DataContext is TypingAttemptsPanelViewModel panel)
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
        if (DataContext is TypingAttemptsPanelViewModel panel)
        {
            panel.ToggleSelectAllCommand.Execute(null);
        }
    }
}
