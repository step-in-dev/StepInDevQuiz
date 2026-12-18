using System.Text.RegularExpressions;

namespace StepInDev.Quiz.Application.Quizzes;

public static partial class QuizVariantTitle
{
    private const string VariantSuffixPrefix = " — вариант ";

    [GeneratedRegex(@"^(?<base>.+?) — вариант (?<n>\d+)$", RegexOptions.CultureInvariant)]
    private static partial Regex VariantSuffixPattern();

    /// <summary>
    /// Returns the next free «{title} — вариант N» for a folder, starting at 2.
    /// Making a variant of «X — вариант 2» yields «X — вариант 3» (no stacked suffixes).
    /// </summary>
    public static string Next(string sourceTitle, IEnumerable<string> titlesInFolder)
    {
        var baseTitle = BaseTitle(sourceTitle);
        var used = new HashSet<int>();
        foreach (var title in titlesInFolder)
        {
            if (TryGetVariantNumber(title, baseTitle, out var number))
            {
                used.Add(number);
            }
        }

        var next = 2;
        while (used.Contains(next))
        {
            next++;
        }

        return baseTitle + VariantSuffixPrefix + next;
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
    /// Splits «X — вариант N» (N ≥ 2) into its base title and number.
    /// </summary>
    public static bool TryParseVariant(string title, out string baseTitle, out int variantNumber)
    {
        baseTitle = string.Empty;
        variantNumber = 0;
        var trimmed = (title ?? string.Empty).Trim();
        var match = VariantSuffixPattern().Match(trimmed);
        if (!match.Success
            || !int.TryParse(match.Groups["n"].Value, out variantNumber)
            || variantNumber < 2)
        {
            variantNumber = 0;
            return false;
        }

        baseTitle = match.Groups["base"].Value.TrimEnd();
        return baseTitle.Length > 0;
    }

    private static bool TryGetVariantNumber(string title, string baseTitle, out int number)
    {
        if (TryParseVariant(title, out var parsedBase, out number)
            && string.Equals(parsedBase, baseTitle, StringComparison.Ordinal))
        {
            return true;
        }

        number = 0;
        return false;
    }
}
