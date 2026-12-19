namespace StepInDev.Quiz.Application.Llm;

/// <summary>
/// Shared tool catalog, search-efficiency rules, and materials user-prompt block
/// for quiz generation, quiz variants, and crossword generation.
/// </summary>
internal static class MaterialPromptGuidance
{
    public const string ToolCatalogBlock = """
        You have tools to inspect that folder:
        - list_files: list text files in the folder (skip if the file list is already in the user message)
        - grep: search file contents with a regular expression
        - read_file: read up to 400 lines of a file, a range of lines, or part of a long line
        """;

    public static string SearchEfficiencyRules(string fallbackInstruction)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackInstruction);
        var fallback = fallbackInstruction.Trim();
        return $$"""
            Search with grep (batching parallel calls when checking multiple terms), then batch independent read_file calls in parallel in one turn using a large limit (up to 400 lines) or omitting limit to read a whole section in one call instead of paging small chunks.
            When a file name in the list clearly matches the requested topic or environment, inspect only that file — do not grep or read sibling files from other courses or topics unless the topic spans them or the first file has no matches.
            When the matching file has 400 lines or fewer, call read_file once from line 1 (offset: 1, limit: 400) instead of grepping and slicing mid-file.
            Do not call a tool again with a similar search. If two searches return no relevant matches for the topic, {{fallback}}.
            """.Trim();
    }

    public static string FormatUserMaterialsBlock(string guidanceLine, string? inlineFileList)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(guidanceLine);
        var header =
            $"\nMaterials folder: available via list_files, grep, and read_file. {guidanceLine.Trim()}";
        if (string.IsNullOrWhiteSpace(inlineFileList))
        {
            return header + "\n";
        }

        return header
            + "\nFiles in materials folder (use grep/read_file directly; do not call list_files for the root folder):\n"
            + inlineFileList.Trim() + "\n";
    }
}
