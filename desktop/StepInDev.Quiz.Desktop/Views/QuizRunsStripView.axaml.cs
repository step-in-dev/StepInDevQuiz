using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizRunsStripView : UserControl
{
    private const string DefaultHintText = "Название необязательно — новые попытки сразу попадут сюда.";
    private const string MoveHintText = "Название необязательно — текущая группа для новых попыток не изменится.";

    private IReadOnlyList<Guid>? _pendingMoveAttemptIds;

    public QuizRunsStripView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Opens the inline new-group flyout in move mode: submitting moves
    /// <paramref name="attemptIds"/> into the created group instead of
    /// starting an empty active group.
    /// </summary>
    internal void OpenNewRunFlyoutForMove(IReadOnlyList<Guid> attemptIds, string title)
    {
        ArgumentNullException.ThrowIfNull(attemptIds);
        _pendingMoveAttemptIds = attemptIds;
        NewRunFlyoutTitle.Text = title;
        NewRunHintText.Text = MoveHintText;
        NewRunSubmitButton.Content = "Перенести";
        (NewRunButton.Flyout as Flyout)?.ShowAt(NewRunButton);
    }

    private void OnNewRunFlyoutOpened(object? sender, EventArgs e)
    {
        NewRunNameBox.Text = string.Empty;
        Dispatcher.UIThread.Post(() => NewRunNameBox.Focus());
    }

    private void OnNewRunFlyoutClosed(object? sender, EventArgs e)
    {
        _pendingMoveAttemptIds = null;
        NewRunFlyoutTitle.Text = "Новая группа";
        NewRunHintText.Text = DefaultHintText;
        NewRunSubmitButton.Content = "Создать";
    }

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

    private void OnCreateRunClick(object? sender, RoutedEventArgs e) => SubmitNewRun();

    private void OnCancelNewRunClick(object? sender, RoutedEventArgs e) => HideNewRunFlyout();

    private void HideNewRunFlyout() => (NewRunButton.Flyout as Flyout)?.Hide();

    private void SubmitNewRun()
    {
        var text = NewRunNameBox.Text;
        var pendingMoveIds = _pendingMoveAttemptIds;
        _pendingMoveAttemptIds = null;
        HideNewRunFlyout();
        if (DataContext is not QuizAttemptsPanelViewModel panel)
        {
            return;
        }

        if (pendingMoveIds is { Count: > 0 } ids)
        {
            _ = panel.MoveAttemptsToNewRunAsync(ids, text);
        }
        else
        {
            panel.StartNewRunCommand.Execute(text);
        }
    }
}
