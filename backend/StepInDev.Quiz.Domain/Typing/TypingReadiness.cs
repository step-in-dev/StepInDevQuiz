using System.Globalization;

namespace StepInDev.Quiz.Domain.Typing;

public sealed record TypingReadinessResult(bool IsReady, IReadOnlyList<string> Issues);

public sealed record TypingLayoutDiagnosis(
    string? Summary,
    bool HasLineBreaksOrTabs,
    bool HasOffLayoutChars,
    bool CanNormalize,
    bool HasManualOffLayoutChars,
    TypingLanguage? SuggestedLanguage);

public static class TypingReadiness
{
    private const int MaxListedChars = 6;

    public static TypingReadinessResult Check(TypingText text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var issues = new List<string>();
        var normalized = TypingTextNormalizer.NormalizeForKeyboard(text.Body, text.Language);
        if (normalized.Length < TypingLimits.MinBodyLength)
        {
            issues.Add("Текст должен содержать минимум 10 символов.");
        }

        var layoutIssue = LayoutIssue(text.Body, text.Language);
        if (layoutIssue is not null)
        {
            issues.Add(layoutIssue);
        }

        return new TypingReadinessResult(issues.Count == 0, issues);
    }

    public static string? LayoutIssue(string? body, TypingLanguage language) =>
        DiagnoseLayout(body, language).Summary;

    public static TypingLayoutDiagnosis DiagnoseLayout(string? body, TypingLanguage language)
    {
        var untypable = TypingTextNormalizer.FindOffLayoutChars(body, language);
        if (untypable.Count == 0)
        {
            return new TypingLayoutDiagnosis(null, false, false, false, false, null);
        }

        var lineBreaks = untypable.Where(TypingTextNormalizer.IsLineBreakOrTab).ToList();
        var other = untypable.Where(ch => !TypingTextNormalizer.IsLineBreakOrTab(ch)).ToList();
        var canNormalize = TypingTextNormalizer.CanImproveByNormalize(body, language);
        var remaining = TypingTextNormalizer.FindOffLayoutChars(
            TypingTextNormalizer.NormalizeForKeyboard(body, language),
            language);
        var hasManual = remaining.Count > 0;
        var suggested = hasManual ? TypingLanguageDetector.SuggestLanguageSwitch(body, language) : null;

        var summary = BuildSummary(body, language, lineBreaks, other, canNormalize, hasManual, suggested);
        return new TypingLayoutDiagnosis(
            summary,
            HasLineBreaksOrTabs: lineBreaks.Count > 0,
            HasOffLayoutChars: other.Count > 0,
            CanNormalize: canNormalize,
            HasManualOffLayoutChars: hasManual,
            SuggestedLanguage: suggested);
    }

    private static string BuildSummary(
        string? body,
        TypingLanguage language,
        IReadOnlyList<char> lineBreaks,
        List<char> other,
        bool canNormalize,
        bool hasManual,
        TypingLanguage? suggested)
    {
        if (other.Count == 0)
        {
            return BuildLineBreakOnlySummary(lineBreaks);
        }

        var listed = FormatOffLayoutLabels(body ?? string.Empty, language);
        var currentBadge = LanguageBadge(language);
        if (suggested is { } target)
        {
            return $"Похоже, текст на языке {LanguageLabel(target)}, а выбрана раскладка {currentBadge}. Переключите язык текста или уберите символы вне раскладки: {listed}.";
        }

        var prefix = BuildOffLayoutPrefix(lineBreaks, currentBadge, listed);
        return prefix + BuildActionSuffix(canNormalize, hasManual);
    }

    private static string BuildLineBreakOnlySummary(IReadOnlyList<char> lineBreaks) =>
        $"Тренажёр печатает текст в одну строку — {DescribeLineBreaks(lineBreaks, accusative: true)} нужно заменить пробелами. Нажмите «Нормализовать для клавиатуры».";

    private static string BuildOffLayoutPrefix(
        IReadOnlyList<char> lineBreaks,
        string currentBadge,
        string listed)
    {
        if (lineBreaks.Count == 0)
        {
            return $"В тексте есть символы вне раскладки {currentBadge}: {listed}.";
        }

        var breakKind = DescribeLineBreaks(lineBreaks, accusative: false);
        return $"В тексте есть {breakKind} и символы вне раскладки {currentBadge}: {listed}.";
    }

    private static string DescribeLineBreaks(IReadOnlyList<char> lineBreaks, bool accusative)
    {
        var hasBreak = lineBreaks.Any(ch => ch is '\r' or '\n');
        var hasTab = lineBreaks.Any(ch => ch == '\t');
        var tab = accusative ? "табуляцию" : "табуляция";
        return (hasBreak, hasTab) switch
        {
            (true, true) => accusative ? "переносы строк и табуляцию" : "переносы строк, табуляция",
            (true, false) => "переносы строк",
            _ => tab
        };
    }

    private static string BuildActionSuffix(bool canNormalize, bool hasManual)
    {
        if (!canNormalize)
        {
            return " Уберите их или смените язык текста.";
        }

        return hasManual
            ? " Нажмите «Нормализовать для клавиатуры», затем уберите оставшиеся символы или смените язык текста."
            : " Нажмите «Нормализовать для клавиатуры».";
    }

    private static string LanguageBadge(TypingLanguage language) => language switch
    {
        TypingLanguage.En => "EN",
        TypingLanguage.Be => "BE",
        _ => "RU"
    };

    private static string LanguageLabel(TypingLanguage language) => language switch
    {
        TypingLanguage.En => "English (EN)",
        TypingLanguage.Be => "Беларуская (BE)",
        _ => "Русский (RU)"
    };

    private static string FormatOffLayoutLabels(string body, TypingLanguage language)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var labels = new List<string>();
        var i = 0;
        while (i < body.Length)
        {
            var isPair = char.IsSurrogatePair(body, i);
            var step = isPair ? 2 : 1;
            var label = isPair ? body.Substring(i, 2) : FormatSingleOffLayoutChar(body[i], language);
            if (label is not null && seen.Add(label))
            {
                labels.Add(label);
            }

            i += step;
        }

        var shown = string.Join(", ", labels.Take(MaxListedChars));
        return labels.Count > MaxListedChars
            ? $"{shown} и ещё {labels.Count - MaxListedChars}"
            : shown;
    }

    private static string? FormatSingleOffLayoutChar(char ch, TypingLanguage language) =>
        TypingTextNormalizer.IsLineBreakOrTab(ch) || TypingTextNormalizer.IsAllowedOnLayout(ch, language)
            ? null
            : FormatChar(ch, language);

    private static string FormatChar(char ch, TypingLanguage language)
    {
        if (char.IsSurrogate(ch))
        {
            return $"U+{(int)ch:X4}";
        }

        var special = FormatSpecialChar(ch);
        if (special is not null)
        {
            return special;
        }

        var script = FormatScriptMismatch(ch, language);
        if (script is not null)
        {
            return script;
        }

        return IsControlOrFormat(ch) ? $"U+{(int)ch:X4}" : ch.ToString();
    }

    private static string? FormatSpecialChar(char ch)
    {
        if (ch is '\n' or '\r')
        {
            return "перенос строки";
        }

        if (ch == '\t')
        {
            return "табуляция";
        }

        if (ch == '\u00A0')
        {
            return "неразрывный пробел";
        }

        if (TypingTextNormalizer.IsSpecialSpace(ch))
        {
            return "пробел (спец.)";
        }

        if (ch == '\u00AD')
        {
            return "мягкий перенос";
        }

        if (TypingTextNormalizer.IsZeroWidthOrBom(ch))
        {
            return "невидимый символ";
        }

        if (ch == '\u0301')
        {
            return "знак ударения";
        }

        return TypingTextNormalizer.IsCombiningMark(ch) ? "диакритика" : null;
    }

    private static string? FormatScriptMismatch(char ch, TypingLanguage language)
    {
        if (language != TypingLanguage.En && TypingTextNormalizer.IsAsciiLatinLetter(ch))
        {
            return $"{ch} (лат.)";
        }

        if (language != TypingLanguage.Be && TypingTextNormalizer.IsBelarusianOnlyLetter(ch))
        {
            return $"{ch} (бел.)";
        }

        if (language == TypingLanguage.Be && TypingTextNormalizer.IsRussianOnlyLetter(ch))
        {
            return $"{ch} (рус.)";
        }

        if (language == TypingLanguage.En && TypingTextNormalizer.IsCyrillicLetter(ch))
        {
            return $"{ch} (кир.)";
        }

        return null;
    }

    private static bool IsControlOrFormat(char ch) =>
        char.IsControl(ch) || CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.Format;
}
