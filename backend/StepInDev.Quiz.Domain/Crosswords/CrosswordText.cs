using System.Globalization;
using System.Text;

namespace StepInDev.Quiz.Domain.Crosswords;

public static class CrosswordText
{
    public static string NormalizeAnswer(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);

        var upper = raw.Trim().ToUpper(CultureInfo.GetCultureInfo("ru-RU"));
        return upper.Replace('Ё', 'Е').Replace('ё', 'Е');
    }

    public static string NormalizeClue(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);

        var trimmed = raw.Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(trimmed.Length);
        foreach (var ch in trimmed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.Format)
            {
                continue;
            }

            builder.Append(ch);
        }

        return builder.ToString().Trim();
    }

    public static string DisplayTitle(string? title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        return string.IsNullOrWhiteSpace(trimmed) ? "Кроссворд" : trimmed;
    }
}
