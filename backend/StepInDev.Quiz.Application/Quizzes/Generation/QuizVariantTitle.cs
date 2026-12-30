using System.Globalization;
using System.Text.RegularExpressions;
using StepInDev.Quiz.Domain;

namespace StepInDev.Quiz.Application.Quizzes;

public static partial class QuizVariantTitle
{
    private const string RussianVariantWord = "вариант";
    private const string BelarusianVariantWord = "варыянт";
    private const string EnglishVariantWord = "variant";
    private const string VariantDashSeparator = " — ";

    [GeneratedRegex(
        @"^(?<base>.+?) — (?<word>вариант|варыянт|variant) (?<n>[0-9]+)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex VariantSuffixPattern();

    /// <summary>
    /// Returns the next free «{title} — вариант/варыянт/variant N» for a folder, starting at 2.
    /// Making a variant of «X — варыянт 2» yields «X — варыянт 3» (no stacked suffixes).
    /// </summary>
    public static string Next(
        string sourceTitle,
        IEnumerable<string> titlesInFolder,
        IEnumerable<string>? sampleTexts = null)
    {
        SplitTitle(sourceTitle, out var baseTitle, out var sourceWord);
        var used = new HashSet<int>();
        string? siblingWord = null;
        foreach (var title in titlesInFolder)
        {
            if (TryGetVariant(title, baseTitle, out var word, out var number))
            {
                used.Add(number);
                siblingWord ??= word;
            }
        }

        var next = 2;
        while (used.Contains(next))
        {
            next++;
        }

        var variantWord = sourceWord
            ?? siblingWord
            ?? DetectVariantWord(sourceTitle, baseTitle, sampleTexts);
        return $"{baseTitle}{VariantDashSeparator}{variantWord} {next}";
    }

    /// <summary>
    /// Strips a recognized « — вариант/варыянт/variant N» suffix, including N &lt; 2,
    /// so a following <see cref="Next"/> call does not stack another suffix.
    /// </summary>
    public static string BaseTitle(string title)
    {
        SplitTitle(title, out var baseTitle, out _);
        return baseTitle;
    }

    /// <summary>
    /// Splits «X — вариант N» / «X — варыянт N» / «X — variant N» (N ≥ 2) into its base title and number.
    /// </summary>
    public static bool TryParseVariant(string title, out string baseTitle, out int variantNumber)
    {
        if (TryReadSuffix(title, out baseTitle, out _, out variantNumber) && variantNumber >= 2)
        {
            return true;
        }

        baseTitle = string.Empty;
        variantNumber = 0;
        return false;
    }

    private static void SplitTitle(string? title, out string baseTitle, out string? suffixWord)
    {
        var trimmed = (title ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            baseTitle = "Без названия";
            suffixWord = null;
            return;
        }

        if (TryReadSuffix(trimmed, out baseTitle, out var word, out _))
        {
            suffixWord = word;
            return;
        }

        baseTitle = trimmed;
        suffixWord = null;
    }

    private static bool TryReadSuffix(
        string? title,
        out string baseTitle,
        out string variantWord,
        out int variantNumber)
    {
        baseTitle = string.Empty;
        variantWord = string.Empty;
        variantNumber = 0;

        var trimmed = (title ?? string.Empty).Trim();
        var match = VariantSuffixPattern().Match(trimmed);
        if (!match.Success)
        {
            return false;
        }

        baseTitle = match.Groups["base"].Value.TrimEnd();
        if (baseTitle.Length == 0)
        {
            return false;
        }

        variantWord = NormalizeVariantWord(match.Groups["word"].Value);
        if (!int.TryParse(
                match.Groups["n"].Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out variantNumber))
        {
            variantNumber = 0;
        }

        return true;
    }

    private static bool TryGetVariant(
        string title,
        string baseTitle,
        out string variantWord,
        out int number)
    {
        if (TryReadSuffix(title, out var parsedBase, out variantWord, out number)
            && number >= 2
            && StringComparer.CurrentCultureIgnoreCase.Equals(parsedBase, baseTitle))
        {
            return true;
        }

        variantWord = string.Empty;
        number = 0;
        return false;
    }

    private static string DetectVariantWord(
        string? sourceTitle,
        string baseTitle,
        IEnumerable<string>? sampleTexts)
    {
        var counts = ScriptLetterCounts.Count(baseTitle);
        if (!string.IsNullOrWhiteSpace(sourceTitle) && sampleTexts is not null)
        {
            foreach (var sample in sampleTexts)
            {
                counts = counts.Add(sample);
            }
        }

        if (counts.Cyrillic > 0)
        {
            return counts.PrefersBelarusian ? BelarusianVariantWord : RussianVariantWord;
        }

        return counts.Latin > 0 ? EnglishVariantWord : RussianVariantWord;
    }

    private static string NormalizeVariantWord(string word)
    {
        if (string.Equals(word, BelarusianVariantWord, StringComparison.OrdinalIgnoreCase))
        {
            return BelarusianVariantWord;
        }

        if (string.Equals(word, EnglishVariantWord, StringComparison.OrdinalIgnoreCase))
        {
            return EnglishVariantWord;
        }

        return RussianVariantWord;
    }
}
