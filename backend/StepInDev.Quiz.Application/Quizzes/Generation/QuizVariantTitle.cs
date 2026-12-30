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
        var baseTitle = BaseTitle(sourceTitle);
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

        var variantWord = ResolveVariantWord(sourceTitle, siblingWord, sampleTexts);
        return $"{baseTitle}{VariantDashSeparator}{variantWord} {next}";
    }

    public static string BaseTitle(string title)
    {
        var trimmed = (title ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return "Без названия";
        }

        var match = VariantSuffixPattern().Match(trimmed);
        return match.Success ? match.Groups["base"].Value.TrimEnd() : trimmed;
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
        baseTitle = string.Empty;
        variantWord = string.Empty;
        variantNumber = 0;

        var trimmed = (title ?? string.Empty).Trim();
        var match = VariantSuffixPattern().Match(trimmed);
        if (!match.Success)
        {
            return false;
        }

        if (!int.TryParse(match.Groups["n"].Value, out variantNumber) || variantNumber < 2)
        {
            variantNumber = 0;
            return false;
        }

        baseTitle = match.Groups["base"].Value.TrimEnd();
        if (baseTitle.Length == 0)
        {
            variantNumber = 0;
            return false;
        }

        variantWord = NormalizeVariantWord(match.Groups["word"].Value);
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
        string sourceTitle,
        string? siblingWord,
        IEnumerable<string>? sampleTexts)
    {
        if (TryParseVariantCore(sourceTitle, out _, out var sourceWord, out _))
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

        foreach (var ch in text)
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
