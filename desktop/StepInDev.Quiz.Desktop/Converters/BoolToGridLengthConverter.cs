using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data.Converters;

namespace StepInDev.Quiz.Desktop.Converters;

/// <summary>
/// Maps <c>true</c> to an absolute pixel <see cref="GridLength"/> (from ConverterParameter) and
/// <c>false</c> to zero width. Pair with per-cell margins (not <c>ColumnSpacing</c>) so a collapsed
/// column does not leave an extra gap.
/// </summary>
public sealed class BoolToGridLengthConverter : IValueConverter
{
    public static BoolToGridLengthConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not true)
        {
            return new GridLength(0);
        }

        var pixels = 65.0;
        if (parameter is string text
            && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            && parsed > 0)
        {
            pixels = parsed;
        }

        return new GridLength(pixels);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
