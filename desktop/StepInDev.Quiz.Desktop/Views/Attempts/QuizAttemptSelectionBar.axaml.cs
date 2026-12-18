using Avalonia.Controls;
using Avalonia.Interactivity;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizAttemptSelectionBar : UserControl
{
    public QuizAttemptSelectionBar()
    {
        InitializeComponent();
    }

    private void OnMoveClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not QuizAttemptsPanelViewModel panel)
        {
            return;
        }

        var rows = panel.ResolveActionRows(pivot: null);
        if (rows.Count == 0)
        {
            return;
        }

        AttemptMovePopover.ShowAt(BulkMoveButton, panel, rows);
    }
}
