using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Converters;

public sealed class PixelsToGridLengthConverter : IValueConverter
{
    public static PixelsToGridLengthConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var pixels = value is double width
            ? width
            : UiPreferences.DefaultTreePaneWidth;
        return new GridLength(pixels);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is GridLength { IsAbsolute: true } length)
        {
            return Math.Clamp(length.Value, UiPreferences.MinTreePaneWidth, UiPreferences.MaxTreePaneWidth);
        }

        return UiPreferences.DefaultTreePaneWidth;
    }
}
