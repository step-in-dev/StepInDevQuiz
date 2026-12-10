using System.Text;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>Row 0 is the header row; row N ≥ 1 is body row N − 1.</summary>
internal readonly record struct TableCellPosition(int Row, int Column);

/// <param name="Truncated">Some pasted cells fell outside the table size limits and were dropped.</param>
internal readonly record struct TablePasteResult(EditableMarkdownTable Table, TableCellPosition FocusCell, bool Truncated);

/// <summary>
/// Spreadsheet-style paste of a copied cell range into the visual table editor.
/// </summary>
internal static class TableGridPaste
{
    /// <summary>
    /// Returns <see langword="null"/> for text without tabs or line breaks: that is a plain single-cell paste.
    /// A cell Excel wrapped in quotes (because it holds a tab, a line break, or a quote) stays one cell,
    /// with its line breaks turned into spaces — table cells cannot hold them.
    /// </summary>
    public static IReadOnlyList<string[]>? TryParseTabularText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        // Spreadsheets end a copied range with a line break.
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd('\n');
        if (!normalized.Contains('\t', StringComparison.Ordinal) && !normalized.Contains('\n', StringComparison.Ordinal))
        {
            return null;
        }

        return ParseRows(normalized);
    }

    /// <summary>
    /// Writes <paramref name="pastedRows"/> starting at <paramref name="start"/>, growing the table up to
    /// <see cref="PromptTableCodec.MaxColumns"/> × <see cref="PromptTableCodec.MaxBodyRows"/> and dropping the rest.
    /// The empty row-header corner is never written.
    /// </summary>
    public static TablePasteResult Apply(
        EditableMarkdownTable current,
        TableCellPosition start,
        IReadOnlyList<string[]> pastedRows,
        bool? hasRowHeaders = null)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(pastedRows);

        var protectCorner = hasRowHeaders ?? current.HasRowHeaders;
        var alignments = current.Alignments.ToList();
        var headers = current.Headers.ToList();
        var rows = current.Rows.Select(static row => row.ToList()).ToList();

        EnsureGridCapacity(alignments, headers, rows, start, pastedRows);

        var lastWritten = start;
        var truncated = false;
        for (var r = 0; r < pastedRows.Count; r++)
        {
            var targetRow = start.Row + r;
            if (targetRow > rows.Count)
            {
                truncated = true;
                break;
            }

            for (var c = 0; c < pastedRows[r].Length; c++)
            {
                var targetColumn = start.Column + c;
                if (targetColumn >= headers.Count)
                {
                    truncated = true;
                    break;
                }

                var target = new TableCellPosition(targetRow, targetColumn);
                if (WriteCell(headers, rows, target, pastedRows[r][c], protectCorner))
                {
                    lastWritten = target;
                }
            }
        }

        return new TablePasteResult(
            new EditableMarkdownTable(alignments, headers, rows.Select(static row => (IReadOnlyList<string>)row).ToList()),
            lastWritten,
            truncated);
    }

    private static void EnsureGridCapacity(
        List<QuizDocxTableAlignment> alignments,
        List<string> headers,
        List<List<string>> rows,
        TableCellPosition start,
        IReadOnlyList<string[]> pastedRows)
    {
        var widest = pastedRows.Count == 0 ? 0 : pastedRows.Max(static row => row.Length);
        var requiredColumns = Math.Min(PromptTableCodec.MaxColumns, Math.Max(headers.Count, start.Column + widest));
        while (headers.Count < requiredColumns)
        {
            alignments.Add(QuizDocxTableAlignment.Left);
            headers.Add(PromptTableCodec.DefaultHeader(headers.Count));
            foreach (var row in rows)
            {
                row.Add(string.Empty);
            }
        }

        var requiredBodyRows = Math.Min(PromptTableCodec.MaxBodyRows, Math.Max(rows.Count, start.Row + pastedRows.Count - 1));
        while (rows.Count < requiredBodyRows)
        {
            rows.Add(Enumerable.Repeat(string.Empty, headers.Count).ToList());
        }
    }

    private static bool WriteCell(
        List<string> headers,
        List<List<string>> rows,
        TableCellPosition target,
        string value,
        bool protectCorner)
    {
        if (target.Row == 0)
        {
            if (target.Column == 0 && protectCorner)
            {
                return false;
            }

            headers[target.Column] = value;
            return true;
        }

        rows[target.Row - 1][target.Column] = value;
        return true;
    }

    private static List<string[]> ParseRows(string text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var index = 0;
        while (true)
        {
            if (index < text.Length && text[index] == '"' && TryReadQuotedCell(text, index, out var quoted, out var next))
            {
                cell.Append(quoted);
                index = next;
            }

            while (index < text.Length && text[index] is not ('\t' or '\n'))
            {
                cell.Append(text[index++]);
            }

            row.Add(cell.ToString().Trim());
            cell.Clear();
            if (index >= text.Length || text[index] == '\n')
            {
                rows.Add([.. row]);
                row.Clear();
            }

            if (index >= text.Length)
            {
                return rows;
            }

            index++;
        }
    }

    /// <summary>
    /// A quote that does not close right before a tab, a line break, or the end is literal text,
    /// not Excel quoting, so the cell is read as-is.
    /// </summary>
    private static bool TryReadQuotedCell(string text, int start, out string value, out int next)
    {
        var builder = new StringBuilder();
        var index = start + 1;
        while (index < text.Length)
        {
            var current = text[index];
            if (current != '"')
            {
                builder.Append(current is '\t' or '\n' ? ' ' : current);
                index++;
            }
            else if (index + 1 < text.Length && text[index + 1] == '"')
            {
                builder.Append('"');
                index += 2;
            }
            else if (index + 1 == text.Length || text[index + 1] is '\t' or '\n')
            {
                value = builder.ToString();
                next = index + 1;
                return true;
            }
            else
            {
                break;
            }
        }

        value = string.Empty;
        next = start;
        return false;
    }
}
