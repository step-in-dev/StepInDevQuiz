using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Flat move popover shown from the selection bar's «В группу ▾» button.
/// A plain <see cref="Flyout"/> opened directly from that button.
/// Host wires <see cref="Configure"/>.
/// </summary>
public partial class AttemptMovePopover : UserControl
{
    private QuizAttemptsPanelViewModel? _panel;
    private IReadOnlyList<Guid> _attemptIds = [];
    private Action? _close;

    public AttemptMovePopover()
    {
        InitializeComponent();
    }

    public static void ShowAt(
        Control anchor,
        QuizAttemptsPanelViewModel panel,
        IReadOnlyList<QuizAttemptRowViewModel> rows)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0)
        {
            return;
        }

        var popover = new AttemptMovePopover();
        var flyout = new Flyout
        {
            Content = popover,
            Placement = PlacementMode.BottomEdgeAlignedLeft,
        };
        popover.Configure(panel, rows, flyout.Hide);
        flyout.Opened += (_, _) => popover.FocusNewGroupBox();
        flyout.ShowAt(anchor);
    }

    public void Configure(
        QuizAttemptsPanelViewModel panel,
        IReadOnlyList<QuizAttemptRowViewModel> rows,
        Action close)
    {
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(close);
        _panel = panel;
        _close = close;
        _attemptIds = rows.Select(row => row.Id).ToList();
        var isSingle = rows.Count == 1;
        SubjectPersonIcon.IsVisible = isSingle;
        SubjectText.Text = isSingle
            ? rows[0].FullName
            : $"{rows.Count} {RussianCopy.Plural(rows.Count, "результат", "результата", "результатов")}";
        ToolTip.SetTip(SubjectPill, isSingle ? rows[0].FullName : null);
        var targets = panel.GetMoveTargetsFor(rows);
        TargetsList.ItemsSource = targets;
        TargetsSection.IsVisible = targets.Count > 0;
        TargetsDivider.IsVisible = targets.Count > 0;
        NewGroupNameBox.Text = string.Empty;
    }

    internal void FocusNewGroupBox() =>
        Dispatcher.UIThread.Post(() => NewGroupNameBox.Focus());

    private void OnTargetClick(object? sender, RoutedEventArgs e)
    {
        if (_panel is null
            || sender is not Button { DataContext: QuizRunOptionViewModel target })
        {
            return;
        }

        var attemptIds = _attemptIds;
        Close();
        _ = _panel.MoveAttemptsToRunAsync(attemptIds, target.RunId);
    }

    private void OnCreateClick(object? sender, RoutedEventArgs e) => SubmitNewGroup();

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
            Close();
        }
    }

    private void SubmitNewGroup()
    {
        if (_panel is null)
        {
            return;
        }

        var attemptIds = _attemptIds;
        var name = NewGroupNameBox.Text;
        Close();
        _ = _panel.MoveAttemptsToNewRunAsync(attemptIds, name);
    }

    private void Close() => _close?.Invoke();
}
