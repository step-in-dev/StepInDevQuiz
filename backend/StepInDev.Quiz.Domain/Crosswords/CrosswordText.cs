using System.Globalization;
using System.Text;

namespace StepInDev.Quiz.Domain.Crosswords;

public enum CrosswordAnswerError
{
    Empty,
    ContainsSpace,
    InvalidChars,
    NoEditableChar,
    TooShort,
    TooLong
}

public static class CrosswordText
{
    public static string NormalizeAnswer(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);

        var upper = raw.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();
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

    public static CrosswordAnswerError? ValidateAnswer(string answer)
    {
        if (answer.Length == 0)
        {
            return CrosswordAnswerError.Empty;
        }

        if (answer.Contains(' ', StringComparison.Ordinal))
        {
            return CrosswordAnswerError.ContainsSpace;
        }

        if (!answer.All(IsAllowedAnswerChar))
        {
            return CrosswordAnswerError.InvalidChars;
        }

        if (!answer.Any(IsEditableAnswerChar))
        {
            return CrosswordAnswerError.NoEditableChar;
        }

        if (answer.Length < CrosswordLimits.MinWordLength)
        {
            return CrosswordAnswerError.TooShort;
        }

        return answer.Length > CrosswordLimits.MaxWordLength ? CrosswordAnswerError.TooLong : null;
    }

    public static string FormatAnswerError(string answer, CrosswordAnswerError error, string emptyMessage) =>
        error switch
        {
            CrosswordAnswerError.Empty => emptyMessage,
            CrosswordAnswerError.ContainsSpace => $"Слово «{answer}» должно быть одним словом без пробелов.",
            _ => $"Слово «{answer}» {FormatAnswerRuleMessage(error)}"
        };

    public static string FormatLineAnswerError(int lineNumber, CrosswordAnswerError error) =>
        error switch
        {
            CrosswordAnswerError.Empty => $"Строка {lineNumber}: пустое слово.",
            CrosswordAnswerError.ContainsSpace => $"Строка {lineNumber}: ответ должен быть одним словом без пробелов.",
            _ => $"Строка {lineNumber}: слово {FormatAnswerRuleMessage(error)}"
        };

    private static string FormatAnswerRuleMessage(CrosswordAnswerError error) =>
        error switch
        {
            CrosswordAnswerError.InvalidChars => "может содержать только буквы, цифры, дефис и апостроф.",
            CrosswordAnswerError.NoEditableChar => "должно содержать хотя бы одну букву или цифру.",
            CrosswordAnswerError.TooShort => $"слишком короткое — минимум {CrosswordLimits.MinWordLength} буквы.",
            CrosswordAnswerError.TooLong => $"слишком длинное — максимум {CrosswordLimits.MaxWordLength} букв.",
            _ => throw new ArgumentOutOfRangeException(nameof(error), error, null)
        };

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
