using System.Globalization;
using System.Text;

namespace StepInDev.Quiz.Domain.Typing;

public static class TypingTextNormalizer
{
    private const string RuPunctuation = "!\"№;%:?*()_+-=.,/\\";
    private const string BePunctuation = "!\"№;%:?*()_+-=.,/'\\";
    private const string TypographicDashes = "—–−‑\u2010\u2012\u2015";
    private const string RussianOnlyLetters = "ИиЩщЪъ";

    public static string NormalizeSpaces(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var ch in text)
        {
            AppendMapped(builder, ch, ref pendingSpace);
        }

        return builder.ToString();
    }

    public static string NormalizeForKeyboard(string? text, TypingLanguage language)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var composed = StripArtifactsAndCompose(text);
        var builder = new StringBuilder(composed.Length);
        var pendingSpace = false;
        foreach (var ch in composed)
        {
            if (ch == '…')
            {
                AppendEllipsis(builder, ref pendingSpace);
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

    internal static string StripArtifactsAndCompose(string text)
    {
        var stripped = new StringBuilder(text.Length);
        foreach (var ch in text.Where(ch => !IsStrippedArtifact(ch)))
        {
            stripped.Append(ch);
        }

        return NormalizeFormCSafe(stripped.ToString());
    }

    private static string NormalizeFormCSafe(string text)
    {
        if (!HasUnpairedSurrogate(text))
        {
            return text.Normalize(NormalizationForm.FormC);
        }

        var result = new StringBuilder(text.Length);
        var chunkStart = 0;
        var i = 0;
        while (i < text.Length)
        {
            if (char.IsSurrogatePair(text, i))
            {
                i += 2;
                continue;
            }

            if (!char.IsSurrogate(text[i]))
            {
                i++;
                continue;
            }

            AppendNormalizedChunk(result, text, chunkStart, i);
            result.Append(text[i]);
            i++;
            chunkStart = i;
        }

        AppendNormalizedChunk(result, text, chunkStart, text.Length);
        return result.ToString();
    }

    private static void AppendNormalizedChunk(StringBuilder target, string source, int start, int end)
    {
        if (end > start)
        {
            target.Append(source.Substring(start, end - start).Normalize(NormalizationForm.FormC));
        }
    }

    private static bool HasUnpairedSurrogate(string text)
    {
        var i = 0;
        while (i < text.Length)
        {
            if (char.IsSurrogatePair(text, i))
            {
                i += 2;
                continue;
            }

            if (char.IsSurrogate(text[i]))
            {
                return true;
            }

            i++;
        }

        return false;
    }

    private static void AppendEllipsis(StringBuilder builder, ref bool pendingSpace)
    {
        AppendMapped(builder, '.', ref pendingSpace);
        AppendMapped(builder, '.', ref pendingSpace);
        AppendMapped(builder, '.', ref pendingSpace);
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

    public static IReadOnlyList<char> FindOffLayoutChars(string? text, TypingLanguage language)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var seen = new HashSet<char>();
        var result = new List<char>();
        foreach (var ch in text)
        {
            if (IsAllowedOnLayout(ch, language) || !seen.Add(ch))
            {
                continue;
            }

            result.Add(ch);
        }

        return result;
    }

    public static bool CanImproveByNormalize(string? text, TypingLanguage language)
    {
        var body = text ?? string.Empty;
        var normalized = NormalizeForKeyboard(body, language);
        if (normalized == body)
        {
            return false;
        }

        var before = FindOffLayoutChars(body, language);
        var after = FindOffLayoutChars(normalized, language);
        return CanImproveByNormalize(body, normalized, before, after);
    }

    internal static bool CanImproveByNormalize(
        string body,
        string normalized,
        IReadOnlyList<char> before,
        IReadOnlyList<char> after)
    {
        if (normalized == body)
        {
            return false;
        }

        if (body.Length > TypingLimits.MaxBodyLength)
        {
            return normalized.Length < body.Length;
        }

        if (normalized.Length > TypingLimits.MaxBodyLength)
        {
            return false;
        }

        return after.Count < before.Count;
    }

    public static int FindNextOffLayoutIndex(
        string? text,
        TypingLanguage language,
        int startIndex,
        bool preferManual = true)
    {
        if (string.IsNullOrEmpty(text))
        {
            return -1;
        }

        var clamped = Math.Clamp(startIndex, 0, text.Length);
        if (clamped > 0 && char.IsSurrogatePair(text, clamped - 1))
        {
            clamped--;
        }

        var match = ScanOffLayout(text, language, clamped, text.Length, preferManual);
        return match >= 0 ? match : ScanOffLayout(text, language, 0, clamped, preferManual);
    }

    private static int ScanOffLayout(
        string text,
        TypingLanguage language,
        int from,
        int to,
        bool preferManual)
    {
        for (var i = from; i < to; i += char.IsSurrogatePair(text, i) ? 2 : 1)
        {
            var isMatch = preferManual
                ? IsManualOffLayoutAt(text, i, language)
                : !IsAllowedOnLayout(text[i], language);
            if (isMatch)
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsManualOffLayoutAt(string text, int index, TypingLanguage language)
    {
        var ch = text[index];
        if (char.IsSurrogate(ch))
        {
            return true;
        }

        if (IsAllowedOnLayout(ch, language) || IsStrippedArtifact(ch))
        {
            return false;
        }

        if (IsCombiningMark(ch) && IsComposedWithPreviousAllowed(text, index, language))
        {
            return false;
        }

        if (IsComposedWithNextAllowed(text, index, language))
        {
            return false;
        }

        return !IsNormalizableChar(ch, language);
    }

    private static bool IsComposedWithPreviousAllowed(string text, int index, TypingLanguage language)
    {
        var prev = PrevNonArtifactIndex(text, index);
        if (prev < 0 || char.IsSurrogate(text[prev]))
        {
            return false;
        }

        var composed = StripArtifactsAndCompose(text.Substring(prev, index - prev + 1));
        return composed.All(ch => IsAllowedOnLayout(ch, language));
    }

    private static bool IsComposedWithNextAllowed(string text, int index, TypingLanguage language)
    {
        var next = NextNonArtifactIndex(text, index);
        if (next < 0 || !IsCombiningMark(text[next]))
        {
            return false;
        }

        var composed = StripArtifactsAndCompose(text.Substring(index, next - index + 1));
        return composed.All(ch => IsAllowedOnLayout(ch, language));
    }

    private static int PrevNonArtifactIndex(string text, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            if (!IsStrippedArtifact(text[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static int NextNonArtifactIndex(string text, int index)
    {
        for (var i = index + 1; i < text.Length; i++)
        {
            if (!IsStrippedArtifact(text[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsNormalizableChar(char ch, TypingLanguage language)
    {
        if (ch == '…')
        {
            return true;
        }

        if (language == TypingLanguage.Ru && IsTypographicSingleQuote(ch))
        {
            return true;
        }

        return MapChar(ch, language) != ch;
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

    public static bool IsAllowedOnLayout(char ch, TypingLanguage language) => language switch
    {
        TypingLanguage.En => ch is >= ' ' and <= '~',
        TypingLanguage.Ru => IsRuChar(ch),
        TypingLanguage.Be => IsBeChar(ch),
        _ => false
    };

    public static bool IsLineBreakOrTab(char ch) => ch is '\r' or '\n' or '\t';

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

    internal static bool IsStrippedArtifact(char ch) =>
        ch == '\u00AD' || ch == '\u0301' || IsZeroWidthOrBom(ch);

    internal static bool IsCombiningMark(char ch) =>
        CharUnicodeInfo.GetUnicodeCategory(ch) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark;

    internal static bool IsSpecialSpace(char ch) =>
        (ch >= '\u2002' && ch <= '\u200A') || ch is '\u202F' or '\u205F' || ch == '\u3000';

    internal static bool IsZeroWidthOrBom(char ch) =>
        ch is '\u200B' or '\u200C' or '\u200D' or '\uFEFF';

    private static bool IsTypographicDoubleQuote(char ch) =>
        ch is '«' or '»' || ch is '„' or '“' || ch == '”';

    private static bool IsTypographicSingleQuote(char ch) =>
        ch is '‘' or '’' || ch is '‚' or 'ʼ' || ch == '´';

    private static bool IsTypographicDash(char ch) =>
        TypographicDashes.Contains(ch);

    private static bool IsNormalizedSpace(char ch) =>
        IsLineBreakOrTab(ch) || ch == '\u00A0' || IsSpecialSpace(ch);

    private static bool IsRuChar(char ch) =>
        ch is ' ' or (>= '0' and <= '9')
        || IsRussianLetter(ch)
        || RuPunctuation.Contains(ch);

    private static bool IsBeChar(char ch)
    {
        if (IsRussianOnlyLetter(ch))
        {
            return false;
        }

        return ch is ' ' or (>= '0' and <= '9')
            || IsCyrillicLetter(ch)
            || BePunctuation.Contains(ch);
    }

    internal static bool IsAsciiLatinLetter(char ch) =>
        ch is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');

    internal static bool IsRussianOnlyLetter(char ch) =>
        RussianOnlyLetters.Contains(ch);

    internal static bool IsBelarusianOnlyLetter(char ch) =>
        ch is 'І' or 'і' or 'Ў' or 'ў';

    internal static bool IsCyrillicLetter(char ch) =>
        IsRussianLetter(ch) || IsBelarusianOnlyLetter(ch);

    private static bool IsRussianLetter(char ch) =>
        ch is (>= 'А' and <= 'я') or 'Ё' or 'ё';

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
