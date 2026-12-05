using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Views;

namespace StepInDev.Quiz.Desktop.Controls;

internal interface IPromptPreviewBlock;

internal sealed record PromptParagraphBlock(
    IReadOnlyList<PromptInlineRun> Runs) : IPromptPreviewBlock;

internal sealed record PromptCodeBlock(
    string Code,
    string? Language) : IPromptPreviewBlock;

internal sealed record PromptTableBlock(
    IReadOnlyList<QuizDocxTableAlignment> Alignments,
    IReadOnlyList<IReadOnlyList<PromptInlineRun>> Headers,
    IReadOnlyList<IReadOnlyList<IReadOnlyList<PromptInlineRun>>> Rows) : IPromptPreviewBlock
{
    public bool HasRowHeaders =>
        Headers.Count > 0 && !Headers[0].Any(static run => run.Text.Trim().Length > 0);
}

/// <summary>
/// Splits a prompt into the blocks the student player renders (<c>prompt-dom.ts</c>).
/// </summary>
internal static class PromptPreviewParser
{
    public static IReadOnlyList<IPromptPreviewBlock> Parse(string? source)
    {
        var lines = PromptMarkdownSyntax.SplitLines(source);
        var result = new List<IPromptPreviewBlock>();
        foreach (var block in PromptMarkdownSyntax.ScanBlocks(lines))
        {
            switch (block.Kind)
            {
                case PromptMarkdownBlockKind.Code:
                    result.Add(new PromptCodeBlock(JoinLines(lines, block.FirstLine + 1, block.EndLine - 1), block.Language));
                    break;
                case PromptMarkdownBlockKind.Table when block.Table is { } table:
                    result.Add(ToTableBlock(table));
                    break;
                default:
                    AddParagraph(result, JoinLines(lines, block.FirstLine, block.EndLine));
                    break;
            }
        }

        return result;
    }

    public static bool HasRichFormatting(string? source) =>
        Parse(source).Any(static block => block switch
        {
            PromptParagraphBlock paragraph => paragraph.Runs.Any(static run => run.IsCode),
            _ => true,
        });

    private static void AddParagraph(List<IPromptPreviewBlock> result, string text)
    {
        var trimmed = text.Trim('\n');
        if (trimmed.Trim().Length == 0)
        {
            return;
        }

        result.Add(new PromptParagraphBlock(PromptMarkdownSyntax.SplitInline(trimmed)));
    }

    private static PromptTableBlock ToTableBlock(PromptMarkdownTable table) =>
        new(
            table.Alignments,
            table.Headers.Select(PromptMarkdownSyntax.ParseTableCell).ToList(),
            table.Rows
                .Select(row => (IReadOnlyList<IReadOnlyList<PromptInlineRun>>)row
                    .Select(PromptMarkdownSyntax.ParseTableCell)
                    .ToList())
                .ToList());

    private static string JoinLines(IReadOnlyList<PromptLine> lines, int start, int end) =>
        string.Join('\n', Enumerable.Range(start, Math.Max(0, end - start)).Select(index => lines[index].Text));
}
