using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace StepInDev.Quiz.Desktop.Converters;

public sealed class PixelsToGridLengthConverter : IValueConverter
{
    public static PixelsToGridLengthConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is double width)
        {
            return new GridLength(width);
        }

        return new GridLength(0);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is GridLength { IsAbsolute: true } length)
        {
            return length.Value;
        }

        return BindingOperations.DoNothing;
    }
}
