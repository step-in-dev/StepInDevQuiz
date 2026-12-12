using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizAttemptSelectionBar : UserControl
{
    public QuizAttemptSelectionBar()
    {
        InitializeComponent();
    }

    private void OnNewGroupFlyoutOpened(object? sender, EventArgs e)
    {
        NewGroupNameBox.Text = string.Empty;
        Dispatcher.UIThread.Post(() => NewGroupNameBox.Focus());
    }

    private void OnNewGroupNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            SubmitNewGroup();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HideNewGroupFlyout();
        }
    }

    private void OnSubmitNewGroupClick(object? sender, RoutedEventArgs e) => SubmitNewGroup();

    private void OnCancelNewGroupClick(object? sender, RoutedEventArgs e) => HideNewGroupFlyout();

    private void HideNewGroupFlyout() => (BulkMoveNewButton.Flyout as Flyout)?.Hide();

    private void SubmitNewGroup()
    {
        var text = NewGroupNameBox.Text;
        HideNewGroupFlyout();
        if (DataContext is QuizAttemptsPanelViewModel panel)
        {
            panel.MoveSelectedToNewRunCommand.Execute(text);
        }
    }
}
