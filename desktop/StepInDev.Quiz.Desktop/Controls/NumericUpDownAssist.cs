using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Keeps <see cref="NumericUpDown"/> from staying visually empty after clear.
/// Avalonia commits empty text to null on LostFocus and often skips pushing a
/// view-model restore back into the text box; this restores Value (and text) after that.
/// </summary>
public static class NumericUpDownAssist
{
    // decimal (not int) so x:Static can set EmptyValue without a cast.
    public static decimal DefaultPort { get; } = UiPreferences.DefaultPort;

    public static decimal DefaultTimeLimitMinutes { get; } = QuizLimits.DefaultTimeLimitMinutes;

    public static decimal DefaultQuestionCount { get; } = QuizGenerationService.DefaultQuestionCount;

    public static readonly AttachedProperty<decimal?> EmptyValueProperty =
        AvaloniaProperty.RegisterAttached<NumericUpDown, decimal?>(
            "EmptyValue",
            typeof(NumericUpDownAssist));

    private static readonly AttachedProperty<decimal?> LastNonNullProperty =
        AvaloniaProperty.RegisterAttached<NumericUpDown, decimal?>(
            "LastNonNull",
            typeof(NumericUpDownAssist));

    private static bool _initialized;

    public static void SetEmptyValue(AvaloniaObject element, decimal? value) =>
        element.SetValue(EmptyValueProperty, value);

    public static decimal? GetEmptyValue(AvaloniaObject element) =>
        element.GetValue(EmptyValueProperty);

    public static void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        InputElement.LostFocusEvent.AddClassHandler<NumericUpDown>(OnLostFocus);
        NumericUpDown.ValueProperty.Changed.AddClassHandler<NumericUpDown>(OnValueChanged);
    }

    private static void OnValueChanged(NumericUpDown control, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.GetNewValue<decimal?>() is { } value)
        {
            control.SetValue(LastNonNullProperty, value);
        }
    }

    private static void OnLostFocus(NumericUpDown control, RoutedEventArgs args)
    {
        // Run after NumericUpDown.OnLostFocus CommitInput, outside its sync flags.
        Dispatcher.UIThread.Post(() => RestoreIfEmpty(control), DispatcherPriority.Input);
    }

    private static void RestoreIfEmpty(NumericUpDown control)
    {
        if (control.Value is not null && !string.IsNullOrWhiteSpace(control.Text))
        {
            return;
        }

        var fallback = GetEmptyValue(control)
            ?? control.GetValue(LastNonNullProperty)
            ?? control.Minimum;

        if (control.Value != fallback)
        {
            control.Value = fallback;
            return;
        }

        // Value already matches fallback but text stayed blank — force a text sync.
        control.Value = null;
        control.Value = fallback;
    }
}
