using System.ComponentModel;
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

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "S2325:Methods and properties that don't access instance data should be static",
        Justification = "Avalonia XAML event handlers must be instance methods.")]
    private void OnAttemptContextMenuOpening(object? sender, CancelEventArgs e)
    {
        if (sender is not ContextMenu menu
            || menu.DataContext is not QuizAttemptRowViewModel row
            || DataContext is not QuizAttemptsPanelViewModel panel)
        {
            return;
        }

        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            if (item.Tag as string == "move")
            {
                PopulateMoveSubmenu(item, row, panel);
            }
            else if (item.Tag as string == "split")
            {
                item.IsVisible = panel.CanSplitRow(row);
            }
        }
    }

    private static void PopulateMoveSubmenu(
        MenuItem moveMenu,
        QuizAttemptRowViewModel row,
        QuizAttemptsPanelViewModel panel)
    {
        moveMenu.Items.Clear();
        var targets = panel.RunsController.Summaries
            .Where(run => run.Id != row.RunId)
            .ToList();
        foreach (var run in targets)
        {
            moveMenu.Items.Add(new MenuItem
            {
                Header = $"{QuizRunsController.FormatLabel(run)} ({run.AttemptCount})",
                Command = panel.MoveAttemptCommand,
                CommandParameter = new MoveAttemptToRunRequest(row.Id, run.Id)
            });
        }

        moveMenu.IsVisible = targets.Count > 0;
    }
}
