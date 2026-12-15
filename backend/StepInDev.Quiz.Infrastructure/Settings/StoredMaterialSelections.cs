using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Infrastructure.Settings;

internal sealed class StoredMaterialSelection
{
    public string? Kind { get; set; }

    public string? Value { get; set; }
}

/// <summary>
/// Maps persisted material selections to domain selections, including the
/// legacy single materials-folder migration.
/// </summary>
internal static class StoredMaterialSelections
{
    public static IReadOnlyList<MaterialSelection> Resolve(
        List<StoredMaterialSelection>? storedMaterials,
        string? legacyMaterialsFolderPath)
    {
        if (storedMaterials is not null)
        {
            var materials = new List<MaterialSelection>(storedMaterials.Count);
            foreach (var stored in storedMaterials)
            {
                if (stored is not null && TryParse(stored, out var selection))
                {
                    materials.Add(selection);
                }
            }

            return materials;
        }

        var legacy = legacyMaterialsFolderPath?.Trim() ?? string.Empty;
        return legacy.Length > 0
            ? [MaterialSelection.Folder(legacy)]
            : BuiltInMaterialCatalog.DefaultSelections;
    }

    public static List<StoredMaterialSelection> ToStored(IReadOnlyList<MaterialSelection>? materials)
    {
        var stored = new List<StoredMaterialSelection>();
        foreach (var material in materials ?? [])
        {
            stored.Add(new StoredMaterialSelection
            {
                Kind = material.Kind switch
                {
                    MaterialSelectionKind.BuiltInPack => "builtin",
                    MaterialSelectionKind.Folder => "folder",
                    MaterialSelectionKind.File => "file",
                    _ => "folder"
                },
                Value = material.Value
            });
        }

        return stored;
    }

    private static bool TryParse(StoredMaterialSelection stored, out MaterialSelection selection)
    {
        selection = null!;
        if (string.IsNullOrWhiteSpace(stored.Value))
        {
            return false;
        }

        var value = stored.Value.Trim();
        switch (stored.Kind?.Trim().ToLowerInvariant())
        {
            case "builtin":
                selection = MaterialSelection.BuiltIn(value);
                return true;
            case "folder":
                selection = MaterialSelection.Folder(value);
                return true;
            case "file":
                selection = MaterialSelection.File(value);
                return true;
            default:
                return false;
        }
    }
}
