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

    private static bool TryGetVariantNumber(string title, string baseTitle, out int number)
    {
        number = 0;
        var trimmed = (title ?? string.Empty).Trim();
        var match = VariantSuffixPattern().Match(trimmed);
        if (!match.Success)
        {
            return false;
        }

        if (!string.Equals(match.Groups["base"].Value.TrimEnd(), baseTitle, StringComparison.Ordinal))
        {
            return false;
        }

        return int.TryParse(match.Groups["n"].Value, out number) && number >= 2;
    }
}
