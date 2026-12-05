using System.Text;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Table cells as the teacher edits them: <c>\|</c> outside inline code is shown as <c>|</c>.
/// </summary>
internal sealed record EditableMarkdownTable(
    IReadOnlyList<QuizDocxTableAlignment> Alignments,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> Rows)
{
    public bool HasRowHeaders =>
        Headers.Count > 0 && string.IsNullOrWhiteSpace(Headers[0]);
}

/// <summary>
/// <see cref="StartOffset"/> is the start of the header line; <see cref="EndOffset"/> is the end
/// of the last body row, before its line break.
/// </summary>
internal sealed record LocatedMarkdownTable(
    int StartOffset,
    int EndOffset,
    EditableMarkdownTable Table);

internal static class PromptTableCodec
{
    public const int MinColumns = 2;
    public const int MaxColumns = 8;
    public const int MinBodyRows = 1;
    public const int MaxBodyRows = 15;

    public static string DefaultHeader(int column) => $"Столбец {column + 1}";

    public static EditableMarkdownTable CreateDefault(int columns = 2, int bodyRows = 2, bool hasRowHeaders = false)
    {
        columns = Math.Clamp(columns, MinColumns, MaxColumns);
        bodyRows = Math.Clamp(bodyRows, MinBodyRows, MaxBodyRows);
        var headers = Enumerable.Range(0, columns)
            .Select(column => hasRowHeaders && column == 0 ? string.Empty : DefaultHeader(column))
            .ToList();
        var rows = Enumerable.Range(0, bodyRows)
            .Select(_ => (IReadOnlyList<string>)Enumerable.Repeat(string.Empty, columns).ToList())
            .ToList();
        var alignments = Enumerable.Repeat(QuizDocxTableAlignment.Left, columns).ToList();
        return new EditableMarkdownTable(alignments, headers, rows);
    }

    public static bool AreEqual(EditableMarkdownTable? left, EditableMarkdownTable? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null
            || !left.Alignments.SequenceEqual(right.Alignments)
            || !left.Headers.SequenceEqual(right.Headers, StringComparer.Ordinal)
            || left.Rows.Count != right.Rows.Count)
        {
            return false;
        }

        return left.Rows.Zip(right.Rows).All(static pair => pair.First.SequenceEqual(pair.Second, StringComparer.Ordinal));
    }

    public static LocatedMarkdownTable? TryFindTableAtCaret(string? source, int caretOffset)
    {
        var text = source ?? string.Empty;
        var caret = Math.Clamp(caretOffset, 0, text.Length);
        var lines = PromptMarkdownSyntax.SplitLines(text);
        foreach (var block in PromptMarkdownSyntax.ScanBlocks(lines))
        {
            if (block.Kind != PromptMarkdownBlockKind.Table || block.Table is null)
            {
                continue;
            }

            var start = lines[block.FirstLine].Start;
            var end = lines[block.EndLine - 1].End;
            if (caret >= start && caret <= end)
            {
                return new LocatedMarkdownTable(start, end, ToEditable(block.Table));
            }
        }

        return null;
    }

    /// <summary>Serializes without a trailing line break.</summary>
    public static string Serialize(EditableMarkdownTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        var columns = table.Headers.Count;
        var builder = new StringBuilder();
        AppendRow(builder, table.Headers, columns);
        builder.Append('\n');
        builder.Append("| ");
        builder.Append(string.Join(" | ", Enumerable.Range(0, columns).Select(column =>
            SeparatorCell(column < table.Alignments.Count ? table.Alignments[column] : QuizDocxTableAlignment.Left))));
        builder.Append(" |");
        foreach (var row in table.Rows)
        {
            builder.Append('\n');
            AppendRow(builder, row, columns);
        }

        return builder.ToString();
    }

    private static EditableMarkdownTable ToEditable(PromptMarkdownTable table) =>
        new(
            table.Alignments,
            table.Headers.Select(UnescapeCell).ToList(),
            table.Rows.Select(row => (IReadOnlyList<string>)row.Select(UnescapeCell).ToList()).ToList());

    private static string UnescapeCell(string cell) =>
        string.Concat(PromptMarkdownSyntax.ParseTableCell(cell)
            .Select(static run => run.IsCode ? $"`{run.Text}`" : run.Text));

    private static void AppendRow(StringBuilder builder, IReadOnlyList<string> cells, int columns)
    {
        builder.Append("| ");
        builder.Append(string.Join(" | ", Enumerable.Range(0, columns).Select(column =>
            EscapeCell(column < cells.Count ? cells[column] : string.Empty))));
        builder.Append(" |");
    }

    private static string EscapeCell(string? cell)
    {
        var flattened = (cell ?? string.Empty)
            .Replace("\r\n", " ", StringComparison.Ordinal)
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();
        return PromptPaste.EscapePipes(flattened);
    }

    private static string SeparatorCell(QuizDocxTableAlignment alignment) =>
        alignment switch
        {
            QuizDocxTableAlignment.Center => ":---:",
            QuizDocxTableAlignment.Right => "---:",
            _ => "---",
        };
}
