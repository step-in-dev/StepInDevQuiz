using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>Row 0 is the header row; row N ≥ 1 is body row N − 1.</summary>
internal readonly record struct TableCellPosition(int Row, int Column);

internal readonly record struct TablePasteResult(EditableMarkdownTable Table, TableCellPosition FocusCell);

/// <summary>
/// Spreadsheet-style paste of a copied cell range into the visual table editor.
/// </summary>
internal static class TableGridPaste
{
    /// <summary>
    /// Returns <see langword="null"/> for text without tabs or line breaks: that is a plain single-cell paste.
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

        return normalized
            .Split('\n')
            .Select(static line => line.Split('\t').Select(static cell => cell.Trim()).ToArray())
            .ToList();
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

        var lastWritten = start;
        for (var r = 0; r < pastedRows.Count; r++)
        {
            var targetRow = start.Row + r;
            if (targetRow > rows.Count)
            {
                break;
            }

            for (var c = 0; c < pastedRows[r].Length; c++)
            {
                var targetColumn = start.Column + c;
                if (targetColumn >= headers.Count)
                {
                    break;
                }

                if (targetRow == 0)
                {
                    if (targetColumn == 0 && protectCorner)
                    {
                        continue;
                    }

                    headers[targetColumn] = pastedRows[r][c];
                }
                else
                {
                    rows[targetRow - 1][targetColumn] = pastedRows[r][c];
                }

                lastWritten = new TableCellPosition(targetRow, targetColumn);
            }
        }

        return new TablePasteResult(
            new EditableMarkdownTable(alignments, headers, rows.Select(static row => (IReadOnlyList<string>)row).ToList()),
            lastWritten);
    }
}
