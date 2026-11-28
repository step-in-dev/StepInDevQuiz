using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace StepInDev.Quiz.Application.Quizzes;

public static partial class QuizDocxPlainText
{
    public static IReadOnlyList<QuizDocxLine> Parse(string? source, bool lineNumbers = false)
    {
        if (string.IsNullOrEmpty(source))
        {
            return [new QuizDocxLine([new QuizDocxSegment(QuizDocxSegmentKind.Text, string.Empty)])];
        }

        var normalized = source.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = new List<QuizDocxLine>();
        foreach (var rawSegment in SplitFences(normalized))
        {
            if (rawSegment.Kind == QuizDocxSegmentKind.CodeLine)
            {
                AppendCodeBlockLines(lines, rawSegment.Text, lineNumbers);
                continue;
            }

            foreach (var inlineSegment in SplitInline(rawSegment.Text))
            {
                AppendProseSegment(lines, inlineSegment);
            }
        }

        if (lines.Count == 0)
        {
            return [new QuizDocxLine([new QuizDocxSegment(QuizDocxSegmentKind.Text, string.Empty)])];
        }

        TrimLineEnds(lines);
        return lines;
    }

    public static IReadOnlyList<QuizDocxLine> PrefixedLines(string prefix, string? source) =>
        PrefixedLines(prefix, Parse(source));

    public static IReadOnlyList<QuizDocxLine> PrefixedLines(string prefix, IReadOnlyList<QuizDocxLine> lines)
    {
        if (lines.Count == 0)
        {
            return [new QuizDocxLine([new QuizDocxSegment(QuizDocxSegmentKind.Text, $"{prefix} ")])];
        }

        // Keep letter/number prefixes off code-only lines so DOCX code-block styling
        // (indent/shading) applies to every CodeLine paragraph, including the first.
        if (IsCodeOnlyLine(lines[0]))
        {
            var separated = new List<QuizDocxLine>(lines.Count + 1)
            {
                new([new QuizDocxSegment(QuizDocxSegmentKind.Text, $"{prefix} ")])
            };
            separated.AddRange(lines);
            return separated;
        }

        var result = new List<QuizDocxLine>(lines.Count);
        result.Add(PrependPrefix(prefix, lines[0]));
        for (var index = 1; index < lines.Count; index++)
        {
            result.Add(lines[index]);
        }

        return result;
    }

    public static QuizDocxLine PrefixedLine(string prefix, string? source)
    {
        var lines = PrefixedLines(prefix, source);
        if (lines.Count == 1)
        {
            return lines[0];
        }

        // Matching columns keep one cell entry; join multi-line bodies with newlines in text runs.
        var segments = new List<QuizDocxSegment>();
        for (var index = 0; index < lines.Count; index++)
        {
            if (index > 0)
            {
                segments.Add(new QuizDocxSegment(QuizDocxSegmentKind.Text, "\n"));
            }

            segments.AddRange(lines[index].Segments);
        }

        return new QuizDocxLine(segments);
    }

    public static IReadOnlyList<QuizDocxSegment> AnswerSegments(string? source)
    {
        var lines = Parse(source);
        if (lines.Count == 0)
        {
            return [new QuizDocxSegment(QuizDocxSegmentKind.Text, string.Empty)];
        }

        if (lines.Count == 1)
        {
            return lines[0].Segments;
        }

        var segments = new List<QuizDocxSegment>();
        for (var index = 0; index < lines.Count; index++)
        {
            if (index > 0)
            {
                segments.Add(new QuizDocxSegment(QuizDocxSegmentKind.Text, "\n"));
            }

            segments.AddRange(lines[index].Segments);
        }

        return segments;
    }

    public static IReadOnlyList<QuizDocxSegment> PlainAnswer(string text) =>
        [new QuizDocxSegment(QuizDocxSegmentKind.Text, text)];

    public static string Flatten(QuizDocxLine line)
    {
        var builder = new StringBuilder();
        foreach (var segment in line.Segments)
        {
            builder.Append(segment.Text);
        }

        return builder.ToString();
    }

    public static string Flatten(IReadOnlyList<QuizDocxSegment> segments)
    {
        var builder = new StringBuilder();
        foreach (var segment in segments)
        {
            builder.Append(segment.Text);
        }

        return builder.ToString();
    }

    private static QuizDocxLine PrependPrefix(string prefix, QuizDocxLine line)
    {
        var prefixText = $"{prefix} ";
        if (line.Segments.Count == 1
            && line.Segments[0].Kind == QuizDocxSegmentKind.Text
            && line.Segments[0].Text.Length == 0)
        {
            return new QuizDocxLine([new QuizDocxSegment(QuizDocxSegmentKind.Text, prefixText)]);
        }

        var segments = new List<QuizDocxSegment>(line.Segments.Count + 1)
        {
            new(QuizDocxSegmentKind.Text, prefixText)
        };
        segments.AddRange(line.Segments);
        return new QuizDocxLine(segments);
    }

    private static List<(QuizDocxSegmentKind Kind, string Text)> SplitFences(string source)
    {
        var sourceLines = source.Split('\n');
        var segments = new List<(QuizDocxSegmentKind Kind, string Text)>();
        var from = 0;
        var index = 0;

        while (index < sourceLines.Length)
        {
            if (!IsFenceLine(sourceLines[index]))
            {
                index += 1;
                continue;
            }

            var close = FindClosingFence(sourceLines, index + 1);
            if (close < 0)
            {
                break;
            }

            PushFenceText(segments, sourceLines, from, index);
            var body = string.Join('\n', sourceLines.AsSpan(index + 1, close - index - 1));
            segments.Add((QuizDocxSegmentKind.CodeLine, body));
            from = close + 1;
            index = close + 1;
        }

        PushFenceText(segments, sourceLines, from, sourceLines.Length);
        if (segments.Count == 0)
        {
            segments.Add((QuizDocxSegmentKind.Text, source));
        }

        return segments;
    }

    private static List<QuizDocxSegment> SplitInline(string source)
    {
        var segments = new List<QuizDocxSegment>();
        var index = 0;
        var textStart = 0;

        while (index < source.Length)
        {
            if (source[index] != '`')
            {
                index += 1;
                continue;
            }

            var close = NextBacktickOnLine(source, index + 1);
            if (close < 0 || close == index + 1)
            {
                index += 1;
                continue;
            }

            if (index > textStart)
            {
                segments.Add(new QuizDocxSegment(
                    QuizDocxSegmentKind.Text,
                    StripLeftoverFences(source[textStart..index])));
            }

            segments.Add(new QuizDocxSegment(
                QuizDocxSegmentKind.InlineCode,
                source[(index + 1)..close]));
            index = close + 1;
            textStart = index;
        }

        if (textStart < source.Length)
        {
            segments.Add(new QuizDocxSegment(
                QuizDocxSegmentKind.Text,
                StripLeftoverFences(source[textStart..])));
        }

        if (segments.Count == 0)
        {
            segments.Add(new QuizDocxSegment(QuizDocxSegmentKind.Text, StripLeftoverFences(source)));
        }

        return segments;
    }

    private static void AppendCodeBlockLines(List<QuizDocxLine> lines, string body, bool lineNumbers)
    {
        if (body.Length == 0)
        {
            lines.Add(new QuizDocxLine([new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, string.Empty)]));
            return;
        }

        var codeLines = body.Split('\n');
        var showLineNumbers = lineNumbers && codeLines.Length >= 2;
        var width = codeLines.Length.ToString(CultureInfo.InvariantCulture).Length;
        for (var index = 0; index < codeLines.Length; index++)
        {
            var code = codeLines[index].TrimEnd();
            if (!showLineNumbers)
            {
                lines.Add(new QuizDocxLine([new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, code)]));
                continue;
            }

            var number = (index + 1).ToString(CultureInfo.InvariantCulture).PadLeft(width);
            lines.Add(new QuizDocxLine(
            [
                new QuizDocxSegment(QuizDocxSegmentKind.CodeLineNumber, $"{number}  "),
                new QuizDocxSegment(QuizDocxSegmentKind.CodeLine, code)
            ]));
        }
    }

    private static void AppendProseSegment(List<QuizDocxLine> lines, QuizDocxSegment segment)
    {
        if (segment.Kind == QuizDocxSegmentKind.InlineCode)
        {
            EnsureProseLine(lines);
            var current = lines[^1];
            var segments = current.Segments.ToList();
            segments.Add(segment);
            lines[^1] = new QuizDocxLine(segments);
            return;
        }

        var parts = segment.Text.Split('\n');
        for (var index = 0; index < parts.Length; index++)
        {
            if (index > 0 || lines.Count == 0 || IsCodeOnlyLine(lines[^1]))
            {
                lines.Add(new QuizDocxLine([]));
            }

            var part = parts[index];
            if (part.Length == 0)
            {
                continue;
            }

            var current = lines[^1];
            var segments = current.Segments.ToList();
            segments.Add(new QuizDocxSegment(QuizDocxSegmentKind.Text, part));
            lines[^1] = new QuizDocxLine(segments);
        }
    }

    private static void EnsureProseLine(List<QuizDocxLine> lines)
    {
        if (lines.Count == 0 || IsCodeOnlyLine(lines[^1]))
        {
            lines.Add(new QuizDocxLine([]));
        }
    }

    private static bool IsCodeOnlyLine(QuizDocxLine line) =>
        line.Segments.Count > 0
        && line.Segments.All(IsCodeSegment);

    private static bool IsCodeSegment(QuizDocxSegment segment) =>
        segment.Kind is QuizDocxSegmentKind.CodeLine or QuizDocxSegmentKind.CodeLineNumber;

    private static void TrimLineEnds(List<QuizDocxLine> lines)
    {
        for (var lineIndex = 0; lineIndex < lines.Count; lineIndex++)
        {
            var segments = lines[lineIndex].Segments;
            if (segments.Count == 0)
            {
                lines[lineIndex] = new QuizDocxLine([new QuizDocxSegment(QuizDocxSegmentKind.Text, string.Empty)]);
                continue;
            }

            var last = segments[^1];
            if (last.Kind != QuizDocxSegmentKind.Text)
            {
                continue;
            }

            var trimmed = last.Text.TrimEnd();
            if (trimmed.Length == last.Text.Length)
            {
                continue;
            }

            var copy = segments.ToList();
            copy[^1] = last with { Text = trimmed };
            lines[lineIndex] = new QuizDocxLine(copy);
        }
    }

    private static void PushFenceText(
        List<(QuizDocxSegmentKind Kind, string Text)> segments,
        string[] lines,
        int start,
        int end)
    {
        if (start >= end)
        {
            return;
        }

        var text = string.Join('\n', lines.AsSpan(start, end - start));
        if (text.Length == 0)
        {
            return;
        }

        segments.Add((QuizDocxSegmentKind.Text, text));
    }

    private static int NextBacktickOnLine(string source, int start)
    {
        for (var index = start; index < source.Length; index++)
        {
            var character = source[index];
            if (character == '\n')
            {
                return -1;
            }

            if (character == '`')
            {
                return index;
            }
        }

        return -1;
    }

    private static int FindClosingFence(string[] lines, int start)
    {
        for (var index = start; index < lines.Length; index++)
        {
            if (IsFenceLine(lines[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool IsFenceLine(string line) => FenceLineRegex().IsMatch(line);

    private static string StripLeftoverFences(string text) =>
        text.Replace("```", string.Empty, StringComparison.Ordinal);

    [GeneratedRegex(
        @"^[ \t]*```(?:[ \t]*[A-Za-z0-9_+-]+)?[ \t]*$",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex FenceLineRegex();
}
