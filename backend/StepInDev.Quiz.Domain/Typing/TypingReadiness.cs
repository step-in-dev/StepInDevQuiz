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
        return Check(text.Body, text.Language);
    }

    public static TypingReadinessResult Check(string? body, TypingLanguage language) =>
        Check(body, language, out _);

    public static TypingReadinessResult Check(
        string? body,
        TypingLanguage language,
        out TypingLayoutDiagnosis diagnosis)
    {
        var text = body ?? string.Empty;
        var normalized = TypingTextNormalizer.NormalizeForKeyboard(text, language);
        var issues = new List<string>();
        if (normalized.Length < TypingLimits.MinBodyLength)
        {
            issues.Add("Текст должен содержать минимум 10 символов.");
        }

        diagnosis = DiagnoseLayout(text, language, normalized);
        if (diagnosis.Summary is not null)
        {
            issues.Add(diagnosis.Summary);
        }

        return new TypingReadinessResult(issues.Count == 0, issues);
    }

    public static string? LayoutIssue(string? body, TypingLanguage language) =>
        DiagnoseLayout(body, language).Summary;

    public static TypingLayoutDiagnosis DiagnoseLayout(string? body, TypingLanguage language)
    {
        var text = body ?? string.Empty;
        var normalized = TypingTextNormalizer.NormalizeForKeyboard(text, language);
        return DiagnoseLayout(text, language, normalized);
    }

    private static TypingLayoutDiagnosis DiagnoseLayout(string body, TypingLanguage language, string normalized)
    {
        var before = TypingTextNormalizer.FindOffLayoutChars(body, language);
        if (before.Count == 0)
        {
            return new TypingLayoutDiagnosis(null, false, false, false, false, null);
        }

        var flags = ScanOffLayoutFlags(before);
        var remaining = TypingTextNormalizer.FindOffLayoutChars(normalized, language);
        var canNormalize = TypingTextNormalizer.CanImproveByNormalize(body, normalized, before, remaining);
        var hasManual = remaining.Count > 0;
        var suggested = hasManual
            ? TypingLanguageDetector.SuggestLanguageSwitch(body, language, remaining.Count)
            : null;

        var summary = BuildSummary(body, language, flags, canNormalize, hasManual, suggested);
        return new TypingLayoutDiagnosis(
            summary,
            HasLineBreaksOrTabs: flags.HasBreak || flags.HasTab,
            HasOffLayoutChars: flags.HasOther,
            CanNormalize: canNormalize,
            HasManualOffLayoutChars: hasManual,
            SuggestedLanguage: suggested);
    }

    private static OffLayoutFlags ScanOffLayoutFlags(IReadOnlyList<char> chars)
    {
        var hasBreak = false;
        var hasTab = false;
        var hasOther = false;
        foreach (var ch in chars)
        {
            if (ch is '\r' or '\n')
            {
                hasBreak = true;
            }
            else if (ch == '\t')
            {
                hasTab = true;
            }
            else
            {
                hasOther = true;
            }
        }

        return new OffLayoutFlags(hasBreak, hasTab, hasOther);
    }

    private static string BuildSummary(
        string body,
        TypingLanguage language,
        OffLayoutFlags flags,
        bool canNormalize,
        bool hasManual,
        TypingLanguage? suggested)
    {
        if (!flags.HasOther)
        {
            return $"В тренажёре текст набирается в одну строку — {DescribeLineBreaks(flags, accusative: true)} нужно заменить пробелами. Нажмите «Подготовить для клавиатуры».";
        }

        var currentBadge = LanguageBadge(language);
        if (suggested is { } target)
        {
            return $"Похоже, текст на {LanguageInPrepositional(target)}, а выбрана раскладка {currentBadge}. Переключите язык текста или уберите лишние символы.";
        }

        var listed = FormatOffLayoutLabels(body, language);

        var prefix = flags.HasBreak || flags.HasTab
            ? $"В тексте есть {DescribeLineBreaks(flags, accusative: false)} и символы вне раскладки {currentBadge}: {listed}."
            : $"В тексте есть символы вне раскладки {currentBadge}: {listed}.";
        return prefix + BuildActionSuffix(canNormalize, hasManual);
    }

    private static string DescribeLineBreaks(OffLayoutFlags flags, bool accusative)
    {
        var tab = accusative ? "табуляцию" : "табуляция";
        return (flags.HasBreak, flags.HasTab) switch
        {
            (true, true) => accusative ? "переносы строк и табуляцию" : "переносы строк, табуляция",
            (true, false) => "переносы строк",
            _ => tab
        };
    }

    private readonly record struct OffLayoutFlags(bool HasBreak, bool HasTab, bool HasOther);

    private static string BuildActionSuffix(bool canNormalize, bool hasManual)
    {
        if (!canNormalize)
        {
            return " Уберите их или смените язык текста.";
        }

        return hasManual
            ? " Нажмите «Подготовить для клавиатуры», затем уберите оставшиеся символы или смените язык текста."
            : " Нажмите «Подготовить для клавиатуры».";
    }

    private static string LanguageBadge(TypingLanguage language) => language switch
    {
        TypingLanguage.En => "EN",
        TypingLanguage.Be => "BE",
        _ => "RU"
    };

    private static string LanguageInPrepositional(TypingLanguage language) => language switch
    {
        TypingLanguage.En => "английском (EN)",
        TypingLanguage.Be => "белорусском (BE)",
        _ => "русском (RU)"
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
            return FormatControlChar(ch);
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

        return IsControlOrFormat(ch) ? FormatControlChar(ch) : ch.ToString();
    }

    private static string FormatControlChar(char ch) => $"служебный символ (U+{(int)ch:X4})";

    private static string? FormatSpecialChar(char ch)
    {
        if (ch == '\u00A0')
        {
            return "неразрывный пробел";
        }

        if (TypingTextNormalizer.IsSpecialSpace(ch))
        {
            return "специальный пробел";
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

        return TypingTextNormalizer.IsCombiningMark(ch) ? "диакритический знак" : null;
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
