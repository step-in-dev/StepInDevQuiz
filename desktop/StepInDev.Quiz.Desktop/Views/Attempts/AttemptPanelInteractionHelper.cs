using Avalonia.Controls;
using Avalonia.Input;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Shared Shift-click range tracking and Esc selection clearing for results panels.
/// </summary>
internal sealed class AttemptPanelInteractionHelper
{
    private static readonly HashSet<Key> ModifierOnlyKeys =
    [
        Key.LeftShift, Key.RightShift,
        Key.LeftCtrl, Key.RightCtrl,
        Key.LeftAlt, Key.RightAlt,
        Key.LWin, Key.RWin,
        Key.System,
    ];

    private readonly UserControl _panel;
    private bool _shiftHeldOnPress;

    public AttemptPanelInteractionHelper(UserControl panel, Control attemptsList)
    {
        _panel = panel;
        attemptsList.AddHandler(
            InputElement.PointerPressedEvent, OnAttemptsPointerPressed, handledEventsToo: true);
        // handledEventsToo: Button marks Space handled, but a Space toggle must still
        // re-sync the Shift flag (see OnPanelKeyDown).
        panel.AddHandler(InputElement.KeyDownEvent, OnPanelKeyDown, handledEventsToo: true);
    }

    public bool ConsumeShiftHeld()
    {
        var isShiftHeld = _shiftHeldOnPress;
        _shiftHeldOnPress = false;
        return isShiftHeld;
    }

    private void OnPanelKeyDown(object? sender, KeyEventArgs e)
    {
        // Modifier-only presses must not set the flag by themselves: a lone Shift
        // tap would leave it stale until the next unhandled key. Non-modifier keys
        // (including Space, which Button marks handled — hence handledEventsToo)
        // re-sync it from the actual modifiers.
        if (!ModifierOnlyKeys.Contains(e.Key))
        {
            _shiftHeldOnPress = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        }

        if (e.Key == Key.Escape
            && !e.Handled
            && _panel.DataContext is IAttemptsPanelHost { Selection.HasSelection: true } panel)
        {
            panel.ClearSelectionCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnAttemptsPointerPressed(object? sender, PointerPressedEventArgs e) =>
        _shiftHeldOnPress = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
}
