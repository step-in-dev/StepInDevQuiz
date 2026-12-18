namespace StepInDev.Quiz.Desktop.Views;

internal readonly record struct TextEditResult(
    string Text,
    int SelectionStart,
    int SelectionEnd);

/// <summary>
/// Pure Markdown edits behind the prompt toolbar and the Ctrl+E / Ctrl+Shift+E shortcuts.
/// </summary>
internal static class PromptFormatting
{
    public const string InlineCodePlaceholder = "код";
    public const string CodeBlockPlaceholder = "код";

    public static TextEditResult ToggleInlineCode(string? source, int selectionStart, int selectionEnd)
    {
        var text = source ?? string.Empty;
        var (start, end) = Normalize(text, selectionStart, selectionEnd);
        if (TouchesCodeFence(text, start, end))
        {
            return new TextEditResult(text, start, end);
        }

        if (start == end)
        {
            var inserted = text.Insert(start, $"`{InlineCodePlaceholder}`");
            return new TextEditResult(inserted, start + 1, start + 1 + InlineCodePlaceholder.Length);
        }

        var selected = text[start..end];
        if (selected.Contains('\n') || selected.Contains('\r'))
        {
            return InsertCodeBlock(text, start, end, language: null);
        }

        if (IsSelectionWrappedWithBackticks(text, start, end, selected))
        {
            var inner = selected[1..^1];
            return new TextEditResult(text.Remove(start, selected.Length).Insert(start, inner), start, start + inner.Length);
        }

        if (IsSelectionSurroundedByBackticks(text, start, end, selected))
        {
            var unwrapped = text.Remove(end, 1).Remove(start - 1, 1);
            return new TextEditResult(unwrapped, start - 1, end - 1);
        }

        var wrapped = text.Insert(end, "`").Insert(start, "`");
        return new TextEditResult(wrapped, start + 1, end + 1);
    }

    private static bool IsSelectionWrappedWithBackticks(string text, int start, int end, string selected)
    {
        if (selected.Length < 3 || selected[0] != '`' || selected[^1] != '`')
        {
            return false;
        }

        return !selected[1..^1].Contains('`')
            && PromptMarkdownSyntax.IsInlineCodeSpan(text, start, end - 1);
    }

    private static bool IsSelectionSurroundedByBackticks(string text, int start, int end, string selected)
    {
        if (start <= 0 || end >= text.Length || text[start - 1] != '`' || text[end] != '`')
        {
            return false;
        }

        return !selected.Contains('`')
            && PromptMarkdownSyntax.IsInlineCodeSpan(text, start - 1, end);
    }

    public static TextEditResult InsertCodeBlock(string? source, int selectionStart, int selectionEnd, string? language)
    {
        var text = source ?? string.Empty;
        var (start, end) = Normalize(text, selectionStart, selectionEnd);
        if (TouchesCodeFence(text, start, end))
        {
            return new TextEditResult(text, start, end);
        }

        var tag = string.IsNullOrWhiteSpace(language) ? string.Empty : language.Trim().ToLowerInvariant();
        var body = start < end ? TrimOneOuterLineBreak(text[start..end]) : string.Empty;
        if (body.Length == 0)
        {
            body = CodeBlockPlaceholder;
        }

        var prefix = start > 0 && !IsLineBreak(text[start - 1]) ? "\n" : string.Empty;
        var suffix = end < text.Length && !IsLineBreak(text[end]) ? "\n" : string.Empty;
        var opening = $"{prefix}```{tag}\n";
        var block = $"{opening}{body}\n```{suffix}";
        var bodyStart = start + opening.Length;
        return new TextEditResult(text[..start] + block + text[end..], bodyStart, bodyStart + body.Length);
    }

    /// <summary>
    /// Puts a block (table) on its own lines. Prose that followed on the same line is pushed
    /// past a blank line so it is not read as another table row.
    /// </summary>
    public static TextEditResult ReplaceRangeWithBlock(string? source, int replaceStart, int replaceEnd, string blockMarkdown)
    {
        ArgumentNullException.ThrowIfNull(blockMarkdown);

        var text = source ?? string.Empty;
        var (start, end) = Normalize(text, replaceStart, replaceEnd);
        var prefix = start > 0 && !IsLineBreak(text[start - 1]) ? "\n" : string.Empty;
        var suffix = end < text.Length && !IsLineBreak(text[end]) ? "\n\n" : string.Empty;
        var caret = start + prefix.Length + blockMarkdown.Length;
        return new TextEditResult(text[..start] + prefix + blockMarkdown + suffix + text[end..], caret, caret);
    }

    /// <summary>
    /// Inserts a new block at <paramref name="position"/>, keeping a blank line between it and an
    /// adjacent table above or prose below: tables directly touching each other or a following line
    /// with «|» merge into one table.
    /// </summary>
    public static TextEditResult InsertBlock(string? source, int position, string blockMarkdown)
    {
        var text = source ?? string.Empty;
        var at = Math.Clamp(position, 0, text.Length);
        var result = ReplaceRangeWithBlock(text, at, at, blockMarkdown);
        if (HasTextOnNextLine(text, at))
        {
            result = result with { Text = result.Text.Insert(result.SelectionEnd, "\n") };
        }

        if (EndsTableOnPreviousLine(text, at))
        {
            result = new TextEditResult(result.Text.Insert(at, "\n"), result.SelectionStart + 1, result.SelectionEnd + 1);
        }

        return result;
    }

    private static bool HasTextOnNextLine(string text, int at)
    {
        if (at == text.Length || !IsLineBreak(text[at]))
        {
            return false;
        }

        var nextLineStart = text[at] == '\r' && at + 1 < text.Length && text[at + 1] == '\n' ? at + 2 : at + 1;
        var nextLineEnd = nextLineStart;
        while (nextLineEnd < text.Length && !IsLineBreak(text[nextLineEnd]))
        {
            nextLineEnd += 1;
        }

        return !string.IsNullOrWhiteSpace(text[nextLineStart..nextLineEnd]);
    }

    private static bool EndsTableOnPreviousLine(string text, int at)
    {
        if (at == 0 || !IsLineBreak(text[at - 1]))
        {
            return false;
        }

        var previousLineEnd = text[at - 1] == '\n' && at >= 2 && text[at - 2] == '\r' ? at - 2 : at - 1;
        return PromptTableCodec.TryFindTableAtCaret(text, previousLineEnd) is not null;
    }

    private static (int Start, int End) Normalize(string text, int selectionStart, int selectionEnd)
    {
        var start = Math.Clamp(Math.Min(selectionStart, selectionEnd), 0, text.Length);
        var end = Math.Clamp(Math.Max(selectionStart, selectionEnd), 0, text.Length);
        return (start, end);
    }

    /// <summary>Backticks or a nested fence inside a code block would change the code itself.</summary>
    private static bool TouchesCodeFence(string text, int start, int end)
    {
        var last = start < end ? end - 1 : end;
        return PromptPaste.IsInsideCodeFence(text, start)
            || PromptPaste.IsInsideCodeFence(text, last)
            || PromptMarkdownSyntax.SplitLines(text).Any(line =>
                line.Start <= last && line.End >= start && PromptMarkdownSyntax.IsFenceLine(line.Text));
    }

    private static string TrimOneOuterLineBreak(string value)
    {
        if (value.StartsWith("\r\n", StringComparison.Ordinal))
        {
            value = value[2..];
        }
        else if (value.Length > 0 && IsLineBreak(value[0]))
        {
            value = value[1..];
        }

        if (value.EndsWith("\r\n", StringComparison.Ordinal))
        {
            return value[..^2];
        }

        return value.Length > 0 && IsLineBreak(value[^1]) ? value[..^1] : value;
    }

    private static bool IsLineBreak(char character) => character is '\n' or '\r';
}
