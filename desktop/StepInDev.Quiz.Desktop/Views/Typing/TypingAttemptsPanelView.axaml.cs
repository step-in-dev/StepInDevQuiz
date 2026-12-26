using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class TypingAttemptsPanelView : UserControl
{
    private static readonly HashSet<Key> ModifierOnlyKeys =
    [
        Key.LeftShift, Key.RightShift,
        Key.LeftCtrl, Key.RightCtrl,
        Key.LeftAlt, Key.RightAlt,
        Key.LWin, Key.RWin,
        Key.System,
    ];

    private readonly AttemptDragDropHandler _dragDrop;
    private bool _shiftHeldOnPress;

    public TypingAttemptsPanelView()
    {
        InitializeComponent();
        _dragDrop = new AttemptDragDropHandler(this);
        AttemptsList.AddHandler(
            InputElement.PointerPressedEvent, OnAttemptsPointerPressed, handledEventsToo: true);
        AddHandler(KeyDownEvent, OnPanelKeyDown, handledEventsToo: true);
    }

    internal AttemptDragDropHandler DragDropHandler => _dragDrop;

    private void OnPanelKeyDown(object? sender, KeyEventArgs e)
    {
        if (!ModifierOnlyKeys.Contains(e.Key))
        {
            _shiftHeldOnPress = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        }

        if (e.Key == Key.Escape
            && !e.Handled
            && DataContext is TypingAttemptsPanelViewModel { Selection.HasSelection: true } panel)
        {
            panel.ClearSelectionCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnAttemptsPointerPressed(object? sender, PointerPressedEventArgs e) =>
        _shiftHeldOnPress = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

    private void OnRowCheckBoxClick(object? sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { DataContext: TypingAttemptRowViewModel row }
            && DataContext is TypingAttemptsPanelViewModel panel)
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
        if (DataContext is TypingAttemptsPanelViewModel panel)
        {
            panel.ToggleSelectAllCommand.Execute(null);
        }
    }
}
