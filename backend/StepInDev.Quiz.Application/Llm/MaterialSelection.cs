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
            : $"{(int)Kind}|{NormalizePathKey(value)}";
    }

    /// <summary>
    /// Compares two custom material paths for deduplication: trailing directory
    /// separators are ignored (except at the root), and on Windows the comparison
    /// is case-insensitive to match the file system.
    /// </summary>
    public static bool PathsEqual(string? left, string? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        return string.Equals(NormalizePathKey(left), NormalizePathKey(right), comparison);
    }

    private static string NormalizePathKey(string value)
    {
        var trimmed = value.Trim();
        if (OperatingSystem.IsWindows())
        {
            trimmed = trimmed.Replace('\\', '/');
        }

        var separators = OperatingSystem.IsWindows() ? "/\\" : "/";
        var rootLength = Path.GetPathRoot(trimmed)?.Length ?? 0;
        var end = trimmed.Length;
        while (end > rootLength && separators.Contains(trimmed[end - 1]))
        {
            end--;
        }

        return end == trimmed.Length ? trimmed : trimmed[..end];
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
        var seen = new HashSet<string>(
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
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
