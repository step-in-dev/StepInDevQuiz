using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace StepInDev.Quiz.Desktop.Controls;

/// <summary>
/// Shows <see cref="ToolTip"/> with the full text only when <see cref="TextBlock"/> trimming
/// actually collapses the line (ellipsis is visible).
/// </summary>
public static class TrimmedToolTipAssist
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<TextBlock, bool>(
            "IsEnabled",
            typeof(TrimmedToolTipAssist));

    static TrimmedToolTipAssist()
    {
        IsEnabledProperty.Changed.AddClassHandler<TextBlock>(OnIsEnabledChanged);
    }

    public static void SetIsEnabled(AvaloniaObject element, bool value) =>
        element.SetValue(IsEnabledProperty, value);

    public static bool GetIsEnabled(AvaloniaObject element) =>
        element.GetValue(IsEnabledProperty);

    private static void OnIsEnabledChanged(TextBlock textBlock, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.GetNewValue<bool>())
        {
            textBlock.LayoutUpdated += OnLayoutUpdated;
            textBlock.PropertyChanged += OnPropertyChanged;
            UpdateTip(textBlock);
        }
        else
        {
            textBlock.LayoutUpdated -= OnLayoutUpdated;
            textBlock.PropertyChanged -= OnPropertyChanged;
            ToolTip.SetTip(textBlock, null);
        }
    }

    private static void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (sender is TextBlock textBlock)
        {
            UpdateTip(textBlock);
        }
    }

    private static void OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is TextBlock textBlock
            && (e.Property == TextBlock.TextProperty || e.Property == TextBlock.TextTrimmingProperty))
        {
            UpdateTip(textBlock);
        }
    }

    private static void UpdateTip(TextBlock textBlock)
    {
        object? tip = IsTrimmed(textBlock) ? textBlock.Text : null;
        if (Equals(ToolTip.GetTip(textBlock), tip))
        {
            return;
        }

        ToolTip.SetTip(textBlock, tip);
    }

    private static bool IsTrimmed(TextBlock textBlock)
    {
        if (textBlock.TextTrimming == TextTrimming.None
            || string.IsNullOrEmpty(textBlock.Text)
            || !textBlock.IsArrangeValid)
        {
            return false;
        }

        return textBlock.TextLayout.TextLines.Any(line => line.HasCollapsed);
    }
}
