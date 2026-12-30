namespace StepInDev.Quiz.Domain.Typing;

public static class TypingLanguageDetector
{
    private const double MinStrongScriptRatio = 0.75;
    private const int MinStrongScriptLetters = 3;

    public static bool TryDetectLanguage(string? text, out TypingLanguage language) =>
        TryDetectLanguage(CountScripts(text), out language);

    public static TypingLanguage? SuggestLanguageSwitch(string? text, TypingLanguage currentLanguage)
    {
        if (string.IsNullOrWhiteSpace(text)
            || TypingTextNormalizer.FindOffLayoutChars(text, currentLanguage).Count == 0)
        {
            return null;
        }

        var currentRemaining = RemainingOffLayoutCount(text, currentLanguage);
        return SuggestLanguageSwitch(text, currentLanguage, currentRemaining);
    }

    internal static TypingLanguage? SuggestLanguageSwitch(
        string? text,
        TypingLanguage currentLanguage,
        int currentRemaining)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var counts = CountScripts(text);
        if (!TryDetectLanguage(counts, out var detected) || detected == currentLanguage)
        {
            return null;
        }

        var targetRemaining = RemainingOffLayoutCount(text, detected);
        if (targetRemaining >= currentRemaining)
        {
            return null;
        }

        if (targetRemaining == 0)
        {
            return detected;
        }

        return HasStrongTargetScript(counts, currentLanguage, detected) ? detected : null;
    }

    private static bool TryDetectLanguage(ScriptLetterCounts counts, out TypingLanguage language)
    {
        var totalLetters = counts.Latin + counts.Cyrillic;
        if (totalLetters == 0)
        {
            language = TypingLanguage.Ru;
            return false;
        }

        if (counts.Latin > counts.Cyrillic)
        {
            language = TypingLanguage.En;
            return true;
        }

        if (counts.PrefersBelarusian)
        {
            language = TypingLanguage.Be;
            return true;
        }

        language = TypingLanguage.Ru;
        return true;
    }

    private static int RemainingOffLayoutCount(string text, TypingLanguage language) =>
        TypingTextNormalizer.FindOffLayoutChars(
            TypingTextNormalizer.NormalizeForKeyboard(text, language),
            language).Count;

    private static bool HasStrongTargetScript(
        ScriptLetterCounts counts,
        TypingLanguage current,
        TypingLanguage target)
    {
        if (current == TypingLanguage.En || target == TypingLanguage.En)
        {
            var total = counts.Latin + counts.Cyrillic;
            var targetLetters = target == TypingLanguage.En ? counts.Latin : counts.Cyrillic;
            return total >= MinStrongScriptLetters
                && targetLetters >= MinStrongScriptLetters
                && targetLetters / (double)total >= MinStrongScriptRatio;
        }

        var exclusiveTotal = counts.BelarusianExclusive + counts.RussianExclusive;
        if (exclusiveTotal == 0)
        {
            return false;
        }

        var targetExclusive = target == TypingLanguage.Be
            ? counts.BelarusianExclusive
            : counts.RussianExclusive;
        return targetExclusive / (double)exclusiveTotal >= MinStrongScriptRatio;
    }

    private static ScriptLetterCounts CountScripts(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return default;
        }

        return ScriptLetterCounts.CountNormalized(TypingTextNormalizer.StripArtifactsAndCompose(text));
    }
}
