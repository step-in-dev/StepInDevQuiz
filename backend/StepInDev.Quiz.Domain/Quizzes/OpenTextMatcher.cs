using System.Globalization;
using System.Text;

namespace StepInDev.Quiz.Domain.Quizzes;

public static class OpenTextMatcher
{
    public static bool IsMatch(string? submittedText, string primaryAccepted, OpenTextRule? rule)
    {
        if (IsSingleKeyMatch(submittedText, primaryAccepted, rule))
        {
            return true;
        }

        return rule?.AdditionalAcceptedAnswers is not null
            && rule.AdditionalAcceptedAnswers.Any(extra => IsSingleKeyMatch(submittedText, extra, rule));
    }

    public static bool IsSingleKeyMatch(string? submittedText, string expectedKey, OpenTextRule? rule)
    {
        var mode = rule?.Mode ?? OpenTextMode.Text;
        return mode switch
        {
            OpenTextMode.Numeric => MatchNumeric(submittedText, expectedKey, rule?.NumericTolerance ?? 0m),
            OpenTextMode.ProgramOutput => MatchProgramOutput(
                submittedText,
                expectedKey,
                rule?.IgnoreWhitespace == true),
            _ => MatchText(submittedText, expectedKey, rule?.CaseSensitive == true)
        };
    }

    public static bool TryParseNumber(string? text, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var trimmed = text.Trim();
        if (!TryReadLeadingSign(trimmed, out var sign, out var digitsStart))
        {
            return false;
        }

        var body = trimmed.AsSpan(digitsStart);
        if (!TryFindDecimalSeparator(body, out var commaIndex))
        {
            return false;
        }

        var digits = commaIndex >= 0
            ? string.Concat(body[..commaIndex], ".", body[(commaIndex + 1)..])
            : trimmed[digitsStart..];

        if (!decimal.TryParse(
                digits,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var parsed))
        {
            return false;
        }

        value = sign * parsed;
        return true;
    }

    private static bool TryReadLeadingSign(ReadOnlySpan<char> trimmed, out int sign, out int digitsStart)
    {
        sign = 1;
        digitsStart = 0;
        if (trimmed[0] is not ('+' or '-'))
        {
            return true;
        }

        if (trimmed[0] == '-')
        {
            sign = -1;
        }

        digitsStart = 1;
        while (digitsStart < trimmed.Length && trimmed[digitsStart] == ' ')
        {
            digitsStart++;
        }

        return digitsStart < trimmed.Length;
    }

    private static bool TryFindDecimalSeparator(ReadOnlySpan<char> body, out int commaIndex)
    {
        commaIndex = -1;
        var hasSeparator = false;
        for (var i = 0; i < body.Length; i++)
        {
            var ch = body[i];
            if (ch is >= '0' and <= '9')
            {
                continue;
            }

            if (ch is not (',' or '.') || hasSeparator)
            {
                return false;
            }

            hasSeparator = true;
            if (ch == ',')
            {
                commaIndex = i;
            }
        }

        return true;
    }

    public static string NormalizeForGrouping(string? text, OpenTextRule? rule)
    {
        var mode = rule?.Mode ?? OpenTextMode.Text;
        return mode switch
        {
            OpenTextMode.Numeric => TryParseNumber(text, out var value)
                ? FormatNumberForGrouping(value)
                : NormalizeText(text),
            OpenTextMode.ProgramOutput => NormalizeProgramOutput(text, rule?.IgnoreWhitespace == true),
            _ => NormalizeText(text)
        };
    }

    public static string GroupingKey(string? text, OpenTextRule? rule)
    {
        var normalized = NormalizeForGrouping(text, rule);
        var mode = rule?.Mode ?? OpenTextMode.Text;
        if (mode == OpenTextMode.ProgramOutput
            || (mode == OpenTextMode.Text && rule?.CaseSensitive == true))
        {
            return normalized;
        }

        if (mode == OpenTextMode.Numeric && TryParseNumber(text, out _))
        {
            return normalized;
        }

        return normalized.ToLowerInvariant();
    }

    public static bool TryPrepareAcceptedAnswer(string? answer, OpenTextRule? rule, out string canonical)
    {
        canonical = string.Empty;
        if (answer is null)
        {
            return false;
        }

        if (rule?.Mode == OpenTextMode.ProgramOutput)
        {
            if (answer.Trim().Length == 0)
            {
                return false;
            }

            canonical = answer;
        }
        else
        {
            canonical = answer.Trim();
            if (canonical.Length == 0)
            {
                return false;
            }
        }

        return rule?.Mode != OpenTextMode.Numeric || TryParseNumber(canonical, out _);
    }

    private static bool MatchText(string? submitted, string expected, bool caseSensitive)
    {
        var left = NormalizeText(submitted);
        var right = NormalizeText(expected);
        return caseSensitive
            ? string.Equals(left, right, StringComparison.Ordinal)
            : string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchNumeric(string? submitted, string expected, decimal tolerance)
    {
        if (!TryParseNumber(submitted, out var submittedValue)
            || !TryParseNumber(expected, out var expectedValue))
        {
            return false;
        }

        try
        {
            return Math.Abs(submittedValue - expectedValue) <= tolerance;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    private static string FormatNumberForGrouping(decimal value)
    {
        if (value == 0m)
        {
            return "0";
        }

        return value.ToString("0.############################", CultureInfo.InvariantCulture);
    }

    private static bool MatchProgramOutput(string? submitted, string expected, bool ignoreWhitespace)
    {
        var left = NormalizeProgramOutput(submitted, ignoreWhitespace);
        var right = NormalizeProgramOutput(expected, ignoreWhitespace);
        return string.Equals(left, right, StringComparison.Ordinal);
    }

    private static string NormalizeText(string? text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        return CollapseWhitespace(trimmed).Replace('ё', 'е').Replace('Ё', 'Е');
    }

    private static string CollapseWhitespace(string text)
    {
        var builder = new StringBuilder(text.Length);
        var inSpace = false;
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!inSpace)
                {
                    builder.Append(' ');
                    inSpace = true;
                }
            }
            else
            {
                builder.Append(ch);
                inSpace = false;
            }
        }

        return builder.ToString();
    }

    private static string NormalizeProgramOutput(string? text, bool ignoreWhitespace)
    {
        var raw = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = raw.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd(' ', '\t');
            if (ignoreWhitespace)
            {
                line = StripSpacesAndTabs(line);
            }

            lines[i] = line;
        }

        var last = lines.Length - 1;
        while (last >= 0 && lines[last].Length == 0)
        {
            last--;
        }

        return last < 0 ? string.Empty : string.Join('\n', lines.AsSpan(0, last + 1).ToArray());
    }

    private static string StripSpacesAndTabs(string line)
    {
        if (line.IndexOfAny([' ', '\t']) < 0)
        {
            return line;
        }

        var builder = new StringBuilder(line.Length);
        foreach (var ch in line.Where(item => item is not ' ' and not '\t'))
        {
            builder.Append(ch);
        }

        return builder.ToString();
    }
}
