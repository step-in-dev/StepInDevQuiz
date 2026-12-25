using System.Text;

namespace StepInDev.Quiz.Domain.Typing;

public static class TypingTextNormalizer
{
    private const string RuPunctuation = "!\"№;%:?*()_+-=.,/\\";
    private const string BePunctuation = "!\"№;%:?*()_+-=.,/'\\";

    public static string NormalizeForKeyboard(string? text, TypingLanguage language)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var ch in text)
        {
            if (ch == '…')
            {
                AppendMapped(builder, '.', ref pendingSpace);
                AppendMapped(builder, '.', ref pendingSpace);
                AppendMapped(builder, '.', ref pendingSpace);
                continue;
            }

            if (language == TypingLanguage.Ru && IsTypographicSingleQuote(ch))
            {
                continue;
            }

            AppendMapped(builder, MapChar(ch, language), ref pendingSpace);
        }

        return builder.ToString();
    }

    private static void AppendMapped(StringBuilder builder, char mapped, ref bool pendingSpace)
    {
        if (mapped == ' ')
        {
            pendingSpace = builder.Length > 0;
            return;
        }

        if (pendingSpace)
        {
            builder.Append(' ');
            pendingSpace = false;
        }

        builder.Append(mapped);
    }

    public static IReadOnlyList<char> FindUntypableChars(string? text) =>
        FindRejectedChars(text, IsKeyboardChar);

    public static IReadOnlyList<char> FindOffLayoutChars(string? text, TypingLanguage language) =>
        FindRejectedChars(text, ch => IsAllowedOnLayout(ch, language));

    public static bool CanImproveByNormalize(string? text, TypingLanguage language)
    {
        var body = text ?? string.Empty;
        var normalized = NormalizeForKeyboard(body, language);
        if (normalized == body)
        {
            return false;
        }

        return FindOffLayoutChars(body, language).Any(ch => !normalized.Contains(ch));
    }

    private static List<char> FindRejectedChars(string? text, Func<char, bool> isAllowed)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var seen = new HashSet<char>();
        var result = new List<char>();
        foreach (var ch in text)
        {
            if (isAllowed(ch) || !seen.Add(ch))
            {
                continue;
            }

            result.Add(ch);
        }

        return result;
    }

    public static bool IsPureLayoutText(string text, TypingLanguage language)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
        {
            return false;
        }

        return text.All(ch => IsAllowedOnLayout(ch, language));
    }

    public const int EstimatedCharsPerMinute = 80;

    public static TypingTextStats ComputeStats(string? body)
    {
        var text = body ?? string.Empty;
        var charCount = text.Length;
        var wordCount = CountWords(text);
        var estimatedSeconds = charCount <= 0
            ? 0
            : Math.Max(1, (int)Math.Ceiling(charCount / (double)EstimatedCharsPerMinute * 60.0));
        return new TypingTextStats(charCount, wordCount, estimatedSeconds);
    }

    private static char MapChar(char ch, TypingLanguage language)
    {
        if (IsTypographicDoubleQuote(ch))
        {
            return '"';
        }

        if (IsTypographicSingleQuote(ch))
        {
            return '\'';
        }

        if (ch == '`' && language == TypingLanguage.Be)
        {
            return '\'';
        }

        if (IsTypographicDash(ch))
        {
            return '-';
        }

        if (ch == '№' && language == TypingLanguage.En)
        {
            return '#';
        }

        return IsNormalizedSpace(ch) ? ' ' : ch;
    }

    private static bool IsTypographicDoubleQuote(char ch) =>
        ch is '«' or '»' || ch is '„' or '“' || ch == '”';

    private static bool IsTypographicSingleQuote(char ch) =>
        ch is '‘' or '’' || ch is '‚' or 'ʼ' || ch == '´';

    private static bool IsTypographicDash(char ch) =>
        ch is '—' or '–' || ch is '−' or '‑';

    private static bool IsNormalizedSpace(char ch) =>
        ch is '\r' or '\n' || ch == '\t' || ch is '\u00A0' or '\u2009' || ch == '\u202F';

    private static bool IsKeyboardChar(char ch)
    {
        if (ch is >= ' ' and <= '~')
        {
            return true;
        }

        return IsRussianLetter(ch) || IsBelarusianLetter(ch) || ch == '№';
    }

    private static bool IsAllowedOnLayout(char ch, TypingLanguage language) => language switch
    {
        TypingLanguage.En => ch is >= ' ' and <= '~',
        TypingLanguage.Ru => IsRuChar(ch),
        TypingLanguage.Be => IsBeChar(ch),
        _ => false
    };

    private static bool IsRuChar(char ch) =>
        ch is ' ' or (>= '0' and <= '9')
        || IsRussianLetter(ch)
        || RuPunctuation.Contains(ch);

    private static bool IsBeChar(char ch)
    {
        if (IsAbsentFromBelarusianLayout(ch))
        {
            return false;
        }

        return ch is ' ' or (>= '0' and <= '9')
            || IsRussianLetter(ch)
            || IsBelarusianLetter(ch)
            || BePunctuation.Contains(ch);
    }

    private static bool IsAbsentFromBelarusianLayout(char ch) =>
        ch is 'И' or 'и' || ch is 'Щ' or 'щ' || ch is 'Ъ' or 'ъ';

    private static bool IsRussianLetter(char ch) =>
        ch is >= 'А' and <= 'я' || ch is 'Ё' or 'ё';

    private static bool IsBelarusianLetter(char ch) =>
        ch is 'І' or 'і' || ch is 'Ў' or 'ў';

    private static int CountWords(string text)
    {
        var count = 0;
        var inWord = false;
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                inWord = false;
                continue;
            }

            if (!inWord)
            {
                count++;
                inWord = true;
            }
        }

        return count;
    }
}
