using System.Text;
using System.Text.RegularExpressions;

namespace StepInDev.Quiz.Application.Quizzes;

public static partial class QuizVariantTitle
{
    private const string RussianVariantWord = "вариант";
    private const string BelarusianVariantWord = "варыянт";
    private const string EnglishVariantWord = "variant";
    private const string VariantDashSeparator = " — ";

    [GeneratedRegex(
        @"^(?<base>.+?) — (?<word>вариант|варыянт|variant) (?<n>\d+)$",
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

        var variantWord = ResolveVariantWord(sourceWord, siblingWord, sourceTitle, sampleTexts);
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
    public static bool TryParseVariant(string title, out string baseTitle, out int variantNumber) =>
        TryParseVariantCore(title, out baseTitle, out _, out variantNumber);

    private static bool TryParseVariantCore(
        string? title,
        out string baseTitle,
        out string variantWord,
        out int variantNumber)
    {
        variantNumber = 0;
        if (!TryReadSuffix(title, out baseTitle, out variantWord, out var numberText)
            || !int.TryParse(numberText, out variantNumber)
            || variantNumber < 2)
        {
            baseTitle = string.Empty;
            variantWord = string.Empty;
            variantNumber = 0;
            return false;
        }

        return true;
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
        out string numberText)
    {
        baseTitle = string.Empty;
        variantWord = string.Empty;
        numberText = string.Empty;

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
        numberText = match.Groups["n"].Value;
        return true;
    }

    private static bool TryGetVariant(
        string title,
        string baseTitle,
        out string variantWord,
        out int number)
    {
        if (TryParseVariantCore(title, out var parsedBase, out variantWord, out number)
            && StringComparer.CurrentCultureIgnoreCase.Equals(parsedBase, baseTitle))
        {
            return true;
        }

        variantWord = string.Empty;
        number = 0;
        return false;
    }

    private static string ResolveVariantWord(
        string? sourceWord,
        string? siblingWord,
        string sourceTitle,
        IEnumerable<string>? sampleTexts)
    {
        if (!string.IsNullOrEmpty(sourceWord))
        {
            return sourceWord;
        }

        if (!string.IsNullOrEmpty(siblingWord))
        {
            return siblingWord;
        }

        return DetectVariantWord(sourceTitle, sampleTexts);
    }

    private static string DetectVariantWord(string? sourceTitle, IEnumerable<string>? sampleTexts)
    {
        var counts = new ScriptCounts();
        AccumulateScriptCounts(sourceTitle, ref counts);
        if (sampleTexts is not null)
        {
            foreach (var sample in sampleTexts)
            {
                AccumulateScriptCounts(sample, ref counts);
            }
        }

        if (counts.Cyrillic > 0)
        {
            return counts.BeExclusive > 0 && counts.BeExclusive >= counts.RuExclusive
                ? BelarusianVariantWord
                : RussianVariantWord;
        }

        return counts.Latin > 0 ? EnglishVariantWord : RussianVariantWord;
    }

    private static void AccumulateScriptCounts(string? text, ref ScriptCounts counts)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        foreach (var ch in Compose(text))
        {
            if (IsAsciiLatin(ch))
            {
                counts.Latin++;
            }
            else if (IsBelarusianOnly(ch))
            {
                counts.Cyrillic++;
                counts.BeExclusive++;
            }
            else if (IsRussianOnly(ch))
            {
                counts.Cyrillic++;
                counts.RuExclusive++;
            }
            else if (IsRussianLetter(ch))
            {
                counts.Cyrillic++;
            }
        }
    }

    private static string Compose(string text)
    {
        try
        {
            return text.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            return text;
        }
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

    private static bool IsAsciiLatin(char ch) => ch is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');

    private static bool IsBelarusianOnly(char ch) => ch is 'І' or 'і' or 'Ў' or 'ў';

    private static bool IsRussianOnly(char ch)
    {
        if (ch is 'И' or 'и')
        {
            return true;
        }

        return ch is 'Щ' or 'щ' or 'Ъ' or 'ъ';
    }

    private static bool IsRussianLetter(char ch) => ch is (>= 'А' and <= 'я') or 'Ё' or 'ё';

    private struct ScriptCounts
    {
        public int Latin;
        public int Cyrillic;
        public int BeExclusive;
        public int RuExclusive;
    }
}
