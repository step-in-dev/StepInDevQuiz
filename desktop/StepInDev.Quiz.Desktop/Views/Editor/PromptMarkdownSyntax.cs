using System.Text.RegularExpressions;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Views;

internal readonly record struct PromptLine(int Start, int End, string Text);

internal enum PromptMarkdownBlockKind
{
    Text,
    Code,
    Table,
}

internal sealed record PromptMarkdownTable(
    IReadOnlyList<QuizDocxTableAlignment> Alignments,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> Rows);

/// <summary>
/// A run of prompt lines: <see cref="FirstLine"/> inclusive, <see cref="EndLine"/> exclusive.
/// Code blocks include both fence lines; table cells keep their raw Markdown text.
/// </summary>
internal sealed record PromptMarkdownBlock(
    PromptMarkdownBlockKind Kind,
    int FirstLine,
    int EndLine,
    string? Language = null,
    PromptMarkdownTable? Table = null);

internal readonly record struct PromptInlineRun(bool IsCode, string Text);

/// <summary>
/// Prompt Markdown subset shared with the student player (<c>code-fences.ts</c>):
/// fenced code blocks, pipe tables, and single-line inline code.
/// </summary>
internal static partial class PromptMarkdownSyntax
{
    public static IReadOnlyList<PromptLine> SplitLines(string? source)
    {
        var text = source ?? string.Empty;
        var lines = new List<PromptLine>();
        var start = 0;
        var index = 0;
        while (index < text.Length)
        {
            var character = text[index];
            if (character is not ('\n' or '\r'))
            {
                index += 1;
                continue;
            }

            lines.Add(new PromptLine(start, index, text[start..index]));
            index += character == '\r' && index + 1 < text.Length && text[index + 1] == '\n' ? 2 : 1;
            start = index;
        }

        lines.Add(new PromptLine(start, text.Length, text[start..]));
        return lines;
    }

    public static IReadOnlyList<PromptMarkdownBlock> ScanBlocks(IReadOnlyList<PromptLine> lines)
    {
        var blocks = new List<PromptMarkdownBlock>();
        var textStart = 0;
        var index = 0;
        while (index < lines.Count)
        {
            var block = TryReadCodeBlock(lines, index) ?? TryReadTable(lines, index);
            if (block is null)
            {
                index += 1;
                continue;
            }

            if (index > textStart)
            {
                blocks.Add(new PromptMarkdownBlock(PromptMarkdownBlockKind.Text, textStart, index));
            }

            blocks.Add(block);
            index = block.EndLine;
            textStart = index;
        }

        if (lines.Count > textStart)
        {
            blocks.Add(new PromptMarkdownBlock(PromptMarkdownBlockKind.Text, textStart, lines.Count));
        }

        return blocks;
    }

    public static IReadOnlyList<PromptInlineRun> SplitInline(string source)
    {
        var runs = new List<PromptInlineRun>();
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
                runs.Add(new PromptInlineRun(false, source[textStart..index]));
            }

            runs.Add(new PromptInlineRun(true, source[(index + 1)..close]));
            index = close + 1;
            textStart = index;
        }

        if (textStart < source.Length)
        {
            runs.Add(new PromptInlineRun(false, source[textStart..]));
        }

        return runs;
    }

    /// <summary>
    /// True when the backticks at <paramref name="open"/> and <paramref name="close"/> pair up as one
    /// inline code span under <see cref="SplitInline"/> rules, not the end of one span and the start of the next.
    /// </summary>
    public static bool IsInlineCodeSpan(string source, int open, int close)
    {
        var index = open;
        while (index > 0 && source[index - 1] is not ('\n' or '\r'))
        {
            index -= 1;
        }

        while (index <= open)
        {
            var tick = source.IndexOf('`', index);
            if (tick < 0 || tick > open)
            {
                return false;
            }

            var pair = NextBacktickOnLine(source, tick + 1);
            if (pair < 0)
            {
                return false;
            }

            if (pair == tick + 1)
            {
                index = tick + 1;
                continue;
            }

            if (tick == open)
            {
                return pair == close;
            }

            index = pair + 1;
        }

        return false;
    }

    /// <summary>Table cell text as the player shows it: <c>\|</c> outside inline code becomes <c>|</c>.</summary>
    public static IReadOnlyList<PromptInlineRun> ParseTableCell(string cell) =>
        SplitInline(cell)
            .Select(static run => run.IsCode
                ? run
                : run with { Text = run.Text.Replace("\\|", "|", StringComparison.Ordinal) })
            .ToList();

    public static bool IsFenceLine(string line) => FenceLineRegex().IsMatch(line);

    public static string? FenceLanguage(string line)
    {
        var match = FenceLineRegex().Match(line);
        return match.Success && match.Groups[1].Success
            ? match.Groups[1].Value.ToLowerInvariant()
            : null;
    }

    private static PromptMarkdownBlock? TryReadCodeBlock(IReadOnlyList<PromptLine> lines, int start)
    {
        if (!IsFenceLine(lines[start].Text))
        {
            return null;
        }

        for (var close = start + 1; close < lines.Count; close++)
        {
            if (IsFenceLine(lines[close].Text))
            {
                return new PromptMarkdownBlock(
                    PromptMarkdownBlockKind.Code,
                    start,
                    close + 1,
                    Language: FenceLanguage(lines[start].Text));
            }
        }

        return null;
    }

    private static PromptMarkdownBlock? TryReadTable(IReadOnlyList<PromptLine> lines, int start)
    {
        var headers = SplitTableCells(lines[start].Text);
        if (headers is null || headers.Count < 2 || start + 1 >= lines.Count)
        {
            return null;
        }

        var separator = SplitTableCells(lines[start + 1].Text);
        if (separator is null || separator.Count != headers.Count)
        {
            return null;
        }

        var alignments = new List<QuizDocxTableAlignment>(separator.Count);
        foreach (var cell in separator)
        {
            if (!TryParseAlignment(cell, out var alignment))
            {
                return null;
            }

            alignments.Add(alignment);
        }

        var rows = new List<IReadOnlyList<string>>();
        var index = start + 2;
        while (index < lines.Count)
        {
            var line = lines[index].Text;
            if (line.Trim().Length == 0
                || IsFenceLine(line)
                || SplitTableCells(line) is not { } cells)
            {
                break;
            }

            rows.Add(NormalizeCellCount(cells, headers.Count));
            index += 1;
        }

        if (rows.Count == 0)
        {
            return null;
        }

        return new PromptMarkdownBlock(
            PromptMarkdownBlockKind.Table,
            start,
            index,
            Table: new PromptMarkdownTable(alignments, headers, rows));
    }

    private static bool TryParseAlignment(string cell, out QuizDocxTableAlignment alignment)
    {
        alignment = QuizDocxTableAlignment.Left;
        if (!SeparatorCellRegex().IsMatch(cell))
        {
            return false;
        }

        var left = cell.StartsWith(':');
        var right = cell.EndsWith(':');
        if (left && right)
        {
            alignment = QuizDocxTableAlignment.Center;
        }
        else if (right)
        {
            alignment = QuizDocxTableAlignment.Right;
        }

        return true;
    }

    private static List<string>? SplitTableCells(string line)
    {
        var raw = new List<string>();
        var current = new System.Text.StringBuilder();
        var hasPipe = false;
        var index = 0;
        while (index < line.Length)
        {
            var character = line[index];
            if (character == '`' && NextBacktickOnLine(line, index + 1) is var close and >= 0)
            {
                current.Append(line, index, close - index + 1);
                index = close + 1;
            }
            else if (character == '\\' && index + 1 < line.Length && line[index + 1] == '|')
            {
                current.Append("\\|");
                index += 2;
            }
            else if (character == '|')
            {
                hasPipe = true;
                raw.Add(current.ToString());
                current.Clear();
                index += 1;
            }
            else
            {
                current.Append(character);
                index += 1;
            }
        }

        if (!hasPipe)
        {
            return null;
        }

        raw.Add(current.ToString());
        if (raw.Count > 0 && raw[0].Trim().Length == 0)
        {
            raw.RemoveAt(0);
        }

        if (raw.Count > 0 && raw[^1].Trim().Length == 0)
        {
            raw.RemoveAt(raw.Count - 1);
        }

        return raw.Select(static cell => cell.Trim()).ToList();
    }

    private static List<string> NormalizeCellCount(List<string> cells, int count)
    {
        if (cells.Count > count)
        {
            return cells.GetRange(0, count);
        }

        while (cells.Count < count)
        {
            cells.Add(string.Empty);
        }

        return cells;
    }

    private static int NextBacktickOnLine(string source, int start)
    {
        for (var index = start; index < source.Length; index++)
        {
            switch (source[index])
            {
                case '\n' or '\r':
                    return -1;
                case '`':
                    return index;
            }
        }

        return -1;
    }

    [GeneratedRegex(
        @"^[ \t]*```(?:[ \t]*([A-Za-z0-9_+-]+))?[ \t]*$",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex FenceLineRegex();

    [GeneratedRegex(@"^:?-{3,}:?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SeparatorCellRegex();
}
