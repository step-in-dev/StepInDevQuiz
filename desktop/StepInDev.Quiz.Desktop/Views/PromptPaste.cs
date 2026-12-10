using System.Text;
using Avalonia.Platform.Storage;

namespace StepInDev.Quiz.Desktop.Views;

internal enum PromptPasteKind
{
    Text,
    ImageFile,
    Bitmap,
}

/// <summary>
/// Chooses how paste into a question prompt should behave when the clipboard
/// may contain an image file, text, and/or a raw bitmap.
/// </summary>
internal static class PromptPaste
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp"
    };

    /// <summary>
    /// Precedence: image file; then real prose text (office paste); then bitmap
    /// (screenshot / «Копировать изображение»). URL-only text with a bitmap is
    /// treated as a browser image-copy fallback and yields <see cref="PromptPasteKind.Bitmap"/>.
    /// Empty/whitespace text never blocks a bitmap.
    /// </summary>
    public static PromptPasteKind Choose(string? imageFilePath, string? text, bool hasBitmap)
    {
        if (imageFilePath is not null)
        {
            return PromptPasteKind.ImageFile;
        }

        var trimmed = text?.Trim();
        var hasText = !string.IsNullOrEmpty(trimmed);
        var textIsUrlFallback = hasText && IsLikelyUrlOnly(trimmed!);

        if (hasText && !textIsUrlFallback)
        {
            return PromptPasteKind.Text;
        }

        if (hasBitmap)
        {
            return PromptPasteKind.Bitmap;
        }

        return PromptPasteKind.Text;
    }

    public static string? TryGetImagePath(IEnumerable<IStorageItem>? files)
    {
        if (files is null)
        {
            return null;
        }

        var first = files.FirstOrDefault();
        if (first is null)
        {
            return null;
        }

        var path = first.TryGetLocalPath();
        return IsSupportedImagePath(path) ? path : null;
    }

    public static string? TryConvertTsvToMarkdownTable(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        normalized = normalized.TrimEnd('\n');
        var lines = normalized.Split('\n');
        if (lines.Length < 2)
        {
            return null;
        }

        if (lines.Any(static line => string.IsNullOrWhiteSpace(line)))
        {
            return null;
        }

        var rows = new List<string[]>(lines.Length);
        var columns = -1;
        var hasNonEmptyFirstColumn = false;
        var hasNonEmptyCell = false;
        foreach (var line in lines)
        {
            var cells = line.Split('\t');
            if (cells.Length < 2)
            {
                return null;
            }

            if (columns < 0)
            {
                columns = cells.Length;
            }
            else if (cells.Length != columns)
            {
                return null;
            }

            rows.Add(TrimCells(cells, ref hasNonEmptyCell, ref hasNonEmptyFirstColumn));
        }

        if (!hasNonEmptyFirstColumn || !hasNonEmptyCell)
        {
            return null;
        }

        return FormatMarkdownTable(rows, columns);
    }

    private static string[] TrimCells(
        string[] cells,
        ref bool hasNonEmptyCell,
        ref bool hasNonEmptyFirstColumn)
    {
        var trimmed = new string[cells.Length];
        for (var index = 0; index < cells.Length; index++)
        {
            trimmed[index] = cells[index].Trim();
            if (trimmed[index].Length == 0)
            {
                continue;
            }

            hasNonEmptyCell = true;
            if (index == 0)
            {
                hasNonEmptyFirstColumn = true;
            }
        }

        return trimmed;
    }

    private static string FormatMarkdownTable(List<string[]> rows, int columns)
    {
        var builder = new StringBuilder();
        AppendMarkdownRow(builder, rows[0]);
        builder.Append('\n');
        AppendSeparatorRow(builder, columns);
        for (var index = 1; index < rows.Count; index++)
        {
            builder.Append('\n');
            AppendMarkdownRow(builder, rows[index]);
        }

        builder.Append('\n');
        return builder.ToString();
    }

    public static string WrapMarkdownTableForInsertion(
        string markdownTable,
        string? existingText,
        int selectionStart,
        int selectionEnd)
    {
        ArgumentNullException.ThrowIfNull(markdownTable);

        var text = existingText ?? string.Empty;
        var start = Math.Clamp(Math.Min(selectionStart, selectionEnd), 0, text.Length);
        var end = Math.Clamp(Math.Max(selectionStart, selectionEnd), 0, text.Length);
        var prefix = start > 0 && !IsLineBreak(text[start - 1]) ? "\n" : string.Empty;
        var suffix = end < text.Length && !IsLineBreak(text[end]) ? "\n" : string.Empty;
        return prefix + markdownTable + suffix;
    }

    public static bool IsInsideCodeFence(string? text, int caretOffset)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var caret = Math.Clamp(caretOffset, 0, text.Length);
        var lineStart = caret;
        while (lineStart > 0 && !IsLineBreak(text[lineStart - 1]))
        {
            lineStart -= 1;
        }

        var lineEnd = caret;
        while (lineEnd < text.Length && !IsLineBreak(text[lineEnd]))
        {
            lineEnd += 1;
        }

        if (PromptMarkdownSyntax.IsFenceLine(text[lineStart..lineEnd]))
        {
            return true;
        }

        if (lineStart == 0)
        {
            return false;
        }

        var before = text[..lineStart]
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        if (before.EndsWith('\n'))
        {
            before = before[..^1];
        }

        if (before.Length == 0)
        {
            return false;
        }

        return before.Split('\n').Count(PromptMarkdownSyntax.IsFenceLine) % 2 == 1;
    }

    public static bool IsSupportedImagePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return ImageExtensions.Contains(Path.GetExtension(path));
    }

    private static bool IsLikelyUrlOnly(string text)
    {
        if (text.Contains('\n', StringComparison.Ordinal)
            || text.Contains('\r', StringComparison.Ordinal))
        {
            return false;
        }

        return Uri.TryCreate(text, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttp
                   || uri.Scheme == Uri.UriSchemeHttps
                   || uri.Scheme == Uri.UriSchemeFile);
    }

    private static bool IsLineBreak(char character) => character is '\n' or '\r';

    private static void AppendMarkdownRow(StringBuilder builder, string[] cells)
    {
        builder.Append("| ");
        builder.Append(string.Join(" | ", cells.Select(EscapePipes)));
        builder.Append(" |");
    }

    private static void AppendSeparatorRow(StringBuilder builder, int columns)
    {
        builder.Append("| ");
        builder.Append(string.Join(" | ", Enumerable.Repeat("---", columns)));
        builder.Append(" |");
    }

    internal static string EscapePipes(string cell)
    {
        var builder = new StringBuilder(cell.Length);
        var index = 0;
        while (index < cell.Length)
        {
            var character = cell[index];
            if (character == '`')
            {
                var close = cell.IndexOf('`', index + 1);
                if (close < 0)
                {
                    builder.Append(character);
                    index += 1;
                    continue;
                }

                builder.Append(cell.AsSpan(index, close - index + 1));
                index = close + 1;
                continue;
            }

            if (character == '\\' && index + 1 < cell.Length && cell[index + 1] == '|')
            {
                builder.Append("\\|");
                index += 2;
                continue;
            }

            if (character == '|')
            {
                builder.Append("\\|");
                index += 1;
                continue;
            }

            builder.Append(character);
            index += 1;
        }

        return builder.ToString();
    }
}
