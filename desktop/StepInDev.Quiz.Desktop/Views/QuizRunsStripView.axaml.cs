using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizRunsStripView : UserControl
{
    public QuizRunsStripView()
    {
        InitializeComponent();
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnChipContextMenuOpening(object? sender, CancelEventArgs e)
    {
        if (sender is ContextMenu menu
            && menu.DataContext is QuizRunChipViewModel chip
            && chip.IsAllRuns)
        {
            e.Cancel = true;
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnNewRunFlyoutOpened(object? sender, EventArgs e)
    {
        NewRunNameBox.Text = string.Empty;
        Dispatcher.UIThread.Post(() => NewRunNameBox.Focus());
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnNewRunNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            SubmitNewRun();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HideNewRunFlyout();
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnCreateRunClick(object? sender, RoutedEventArgs e) => SubmitNewRun();

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnCancelNewRunClick(object? sender, RoutedEventArgs e) => HideNewRunFlyout();

    private void HideNewRunFlyout() => (NewRunButton.Flyout as Flyout)?.Hide();

    private void SubmitNewRun()
    {
        var text = NewRunNameBox.Text;
        HideNewRunFlyout();
        if (DataContext is QuizAttemptsPanelViewModel panel)
        {
            panel.StartNewRunCommand.Execute(text);
        }
    }
}
