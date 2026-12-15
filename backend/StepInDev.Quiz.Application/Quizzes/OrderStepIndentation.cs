namespace StepInDev.Quiz.Application.Quizzes;

/// <summary>
/// Canonical leading-indentation handling for one-line <c>Order</c> steps (1D Parsons).
/// Steps are stored as leading ASCII spaces before the step body, e.g. <c>    `print(i)`</c>.
/// The helper also tolerates leading spaces inside a full-line inline-code span,
/// leading tabs (expanded to <see cref="TabWidth"/> spaces), and plain indented lines.
/// </summary>
internal static class OrderStepIndentation
{
    public const int TabWidth = 4;

    public const int MaxRenderIndentSpaces = 16;

    public static (int IndentSpaces, string Body) Split(string? raw)
    {
        if (raw is null)
        {
            return (0, string.Empty);
        }

        var value = StripLeadingLineBreaks(raw.TrimEnd());
        if (value.Contains('\n') || value.Contains('\r'))
        {
            return (0, value);
        }

        var (outerIndent, restIndex) = CountLeadingIndent(value, 0);
        var rest = value[restIndex..];
        if (!IsFullLineCodeSpan(rest))
        {
            return (outerIndent, rest);
        }

        var inner = rest[1..^1];
        var (innerIndent, innerIndex) = CountLeadingIndent(inner, 0);
        var trimmedInner = inner[innerIndex..];
        if (trimmedInner.Length == 0)
        {
            return (0, string.Empty);
        }

        return innerIndent > 0
            ? (outerIndent + innerIndent, $"`{trimmedInner}`")
            : (outerIndent, rest);
    }

    public static string NormalizeSingleStep(string? raw)
    {
        var (indentSpaces, body) = Split(raw);
        return string.IsNullOrWhiteSpace(body)
            ? string.Empty
            : new string(' ', indentSpaces) + body;
    }

    public static List<string> NormalizeGeneratedSteps(IReadOnlyList<string?> rawSteps)
    {
        ArgumentNullException.ThrowIfNull(rawSteps);

        var splits = rawSteps.Select(Split).ToList();
        var minIndent = MinIndent(splits);
        var result = new List<string>(splits.Count);
        foreach (var (indentSpaces, body) in splits)
        {
            result.Add(string.IsNullOrWhiteSpace(body)
                ? string.Empty
                : new string(' ', indentSpaces - minIndent) + body);
        }

        return result;
    }

    private static int MinIndent(List<(int IndentSpaces, string Body)> splits)
    {
        var minIndent = int.MaxValue;
        foreach (var (indentSpaces, body) in splits)
        {
            if (!string.IsNullOrWhiteSpace(body) && indentSpaces < minIndent)
            {
                minIndent = indentSpaces;
            }
        }

        return minIndent == int.MaxValue ? 0 : minIndent;
    }

    private static string StripLeadingLineBreaks(string value)
    {
        var index = 0;
        while (index < value.Length && value[index] is '\r' or '\n')
        {
            index++;
        }

        return index == 0 ? value : value[index..];
    }

    private static (int IndentSpaces, int Index) CountLeadingIndent(string value, int start)
    {
        var indent = 0;
        var index = start;
        while (index < value.Length && value[index] is ' ' or '\t')
        {
            indent += value[index] == '\t' ? TabWidth : 1;
            index++;
        }

        return (indent, index);
    }

    private static bool IsFullLineCodeSpan(string rest) =>
        rest.Length >= 3
        && rest[0] == '`'
        && rest[^1] == '`'
        && rest.IndexOf('`', 1) == rest.Length - 1;
}
