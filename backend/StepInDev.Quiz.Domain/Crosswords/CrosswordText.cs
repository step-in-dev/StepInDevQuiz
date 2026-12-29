using System.Globalization;
using System.Text;

namespace StepInDev.Quiz.Domain.Crosswords;

public static class CrosswordText
{
    public static string NormalizeAnswer(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);

        var upper = raw.Trim().ToUpperInvariant();
        if (upper.Length == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(upper.Length);
        foreach (var ch in upper)
        {
            builder.Append(NormalizeAnswerChar(ch));
        }

        return builder.ToString();
    }

    public static bool IsFixedSeparator(char ch) => ch is '-' or '\'';

    public static bool IsEditableAnswerChar(char ch) =>
        char.IsLetter(ch) || char.IsAsciiDigit(ch);

    public static bool IsAllowedAnswerChar(char ch) =>
        IsEditableAnswerChar(ch) || IsFixedSeparator(ch);

    private static char NormalizeAnswerChar(char ch) => ch switch
    {
        '–' or '—' => '-',
        '’' or 'ʼ' or '‘' => '\'',
        'Á' => 'A',
        'É' => 'E',
        'Í' => 'I',
        'Ó' => 'O',
        'Ú' or 'Ü' => 'U',
        _ => ch
    };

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

    public static bool IsDefaultTitle(string? title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        return trimmed.Length == 0
            || trimmed.Equals("Кроссворд", StringComparison.OrdinalIgnoreCase);
    }
}
