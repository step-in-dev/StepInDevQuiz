namespace StepInDev.Quiz.Application.Llm;

/// <summary>Kind of material source selected for LLM generation.</summary>
public enum MaterialSelectionKind
{
    BuiltInPack = 0,
    Folder = 1,
    File = 2
}

/// <summary>
/// One selected material source: a built-in pack id, a custom folder path,
/// or a custom file path. Persisted for quiz and crossword generation separately.
/// </summary>
public sealed record MaterialSelection(MaterialSelectionKind Kind, string Value)
{
    public static MaterialSelection BuiltIn(string packId) => new(MaterialSelectionKind.BuiltInPack, packId);

    public static MaterialSelection Folder(string path) => new(MaterialSelectionKind.Folder, path);

    public static MaterialSelection File(string path) => new(MaterialSelectionKind.File, path);

    internal string DedupeKey()
    {
        var value = Value?.Trim() ?? string.Empty;
        return Kind == MaterialSelectionKind.BuiltInPack
            ? $"{(int)Kind}|{value.ToLowerInvariant()}"
            : $"{(int)Kind}|{value}";
    }

    /// <summary>
    /// Trims values, drops blank/undefined entries, and deduplicates while
    /// preserving order. Null input normalizes to an empty list; an explicit
    /// empty list stays empty (it means "no materials", not "use defaults").
    /// </summary>
    public static IReadOnlyList<MaterialSelection> NormalizeList(IReadOnlyList<MaterialSelection>? selections)
    {
        if (selections is null || selections.Count == 0)
        {
            return [];
        }

        var result = new List<MaterialSelection>(selections.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var selection in selections)
        {
            if (selection is null
                || !Enum.IsDefined(selection.Kind)
                || string.IsNullOrWhiteSpace(selection.Value))
            {
                continue;
            }

            var normalized = selection with { Value = selection.Value.Trim() };
            if (seen.Add(normalized.DedupeKey()))
            {
                result.Add(normalized);
            }
        }

        return result;
    }
}
