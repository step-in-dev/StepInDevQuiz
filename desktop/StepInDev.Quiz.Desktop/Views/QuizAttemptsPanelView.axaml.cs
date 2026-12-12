using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class QuizAttemptsPanelView : UserControl
{
    private readonly AttemptDragDropHandler _dragDrop;
    private bool _shiftHeldOnPress;

    public QuizAttemptsPanelView()
    {
        InitializeComponent();
        _dragDrop = new AttemptDragDropHandler(this);
        AttemptsList.AddHandler(
            InputElement.PointerPressedEvent, OnAttemptsPointerPressed, handledEventsToo: true);
        // handledEventsToo: Button marks Space handled, but a Space toggle must still
        // re-sync the Shift flag (see OnPanelKeyDown).
        AddHandler(KeyDownEvent, OnPanelKeyDown, handledEventsToo: true);
    }

    internal AttemptDragDropHandler DragDropHandler => _dragDrop;

    private void OnPanelKeyDown(object? sender, KeyEventArgs e)
    {
        // Modifier-only presses must not set the flag by themselves: a lone Shift
        // tap would leave it stale until the next unhandled key. Non-modifier keys
        // (including Space, which Button marks handled — hence handledEventsToo)
        // re-sync it from the actual modifiers.
        if (!IsModifierOnlyKey(e.Key))
        {
            _shiftHeldOnPress = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        }

        if (e.Key == Key.Escape
            && !e.Handled
            && DataContext is QuizAttemptsPanelViewModel { Selection.HasSelection: true } panel)
        {
            panel.ClearSelectionCommand.Execute(null);
            e.Handled = true;
        }
    }

    private static readonly HashSet<Key> ModifierOnlyKeys =
    [
        Key.LeftShift, Key.RightShift,
        Key.LeftCtrl, Key.RightCtrl,
        Key.LeftAlt, Key.RightAlt,
        Key.LWin, Key.RWin,
        Key.System,
    ];

    private static bool IsModifierOnlyKey(Key key) => ModifierOnlyKeys.Contains(key);

    private void OnAttemptsPointerPressed(object? sender, PointerPressedEventArgs e) =>
        _shiftHeldOnPress = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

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
            var isShiftHeld = _shiftHeldOnPress;
            _shiftHeldOnPress = false;
            panel.ToggleRowSelection(row, isShiftHeld);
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

    private void OnMoveRowMenuItemClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: QuizAttemptRowViewModel row }
            || DataContext is not QuizAttemptsPanelViewModel panel)
        {
            return;
        }

        var rows = panel.ResolveActionRows(row);
        var popover = new AttemptMovePopover();
        var flyout = new Flyout
        {
            Content = popover,
            Placement = PlacementMode.BottomEdgeAlignedLeft,
        };
        popover.Configure(panel, rows, flyout.Hide);
        flyout.Opened += (_, _) => popover.FocusNewGroupBox();
        var anchor = FindRowBorder(row) ?? (Control)AttemptsList;
        // Defer until the context menu has closed so showing the flyout is
        // not swallowed by menu teardown.
        Dispatcher.UIThread.Post(() =>
        {
            if (anchor.IsAttachedToVisualTree())
            {
                flyout.ShowAt(anchor);
            }
        });
    }

    private Border? FindRowBorder(QuizAttemptRowViewModel row) =>
        AttemptsList.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border =>
                border.Classes.Contains("attempt-item")
                && ReferenceEquals(border.DataContext, row));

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
