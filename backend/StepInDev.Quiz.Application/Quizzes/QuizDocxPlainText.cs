using System.Text;
using System.Text.RegularExpressions;

namespace StepInDev.Quiz.Application.Quizzes;

public static partial class QuizDocxPlainText
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        normalized = StripFencedBlocks(normalized);
        normalized = normalized.Replace("```", string.Empty, StringComparison.Ordinal);
        return TrimLineEnds(normalized);
    }

    public static IReadOnlyList<string> ToLines(string text)
    {
        if (text.Length == 0)
        {
            return [string.Empty];
        }

        return text.Split('\n');
    }

    public static IReadOnlyList<string> PrefixedLines(string prefix, string normalizedText) =>
        ToLines(PrefixedText(prefix, normalizedText));

    public static string PrefixedText(string prefix, string normalizedText)
    {
        var lines = ToLines(normalizedText);
        if (lines.Count == 0)
        {
            return $"{prefix} ";
        }

        if (lines.Count == 1)
        {
            return $"{prefix} {lines[0]}";
        }

        var builder = new StringBuilder();
        builder.Append(prefix).Append(' ').Append(lines[0]);
        for (var index = 1; index < lines.Count; index++)
        {
            builder.Append('\n').Append(lines[index]);
        }

        return builder.ToString();
    }

    private static string StripFencedBlocks(string text)
    {
        return FenceBlockRegex().Replace(text, static match =>
        {
            var body = match.Groups[1].Value;
            return body.Trim('\n');
        });
    }

    private static string TrimLineEnds(string text)
    {
        var lines = text.Split('\n');
        var builder = new StringBuilder(text.Length);
        for (var index = 0; index < lines.Length; index++)
        {
            if (index > 0)
            {
                builder.Append('\n');
            }

            builder.Append(lines[index].TrimEnd());
        }

        return builder.ToString();
    }

    // Opening fence on its own line (optional language tag), body, closing fence line.
    [GeneratedRegex(
        @"^[ \t]*```[^\n]*\n(.*?)^[ \t]*```[ \t]*",
        RegexOptions.Multiline | RegexOptions.Singleline,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex FenceBlockRegex();
}
