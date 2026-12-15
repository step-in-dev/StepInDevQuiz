using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Reflection;

namespace StepInDev.Quiz.Application.Llm;

/// <summary>One bundled material pack shipped inside the application.</summary>
public sealed record BuiltInMaterialPack(
    string Id,
    string DisplayName,
    string Description,
    string VirtualFolderName,
    string ArchivePrefix);

/// <summary>
/// Registry of built-in material packs and access to their files inside the
/// embedded <c>StepInDev.Quiz.Application.Materials.zip</c> resource.
/// </summary>
public static class BuiltInMaterialCatalog
{
    internal const string ManifestResourceName = "StepInDev.Quiz.Application.Materials.zip";
    internal const string StepInDevPackId = "stepindev";
    internal const string ProgramsRbPackId = "programs-rb";

    private static readonly Lazy<Dictionary<string, byte[]>> Entries =
        new(LoadEntries, isThreadSafe: true);

    public static IReadOnlyList<BuiltInMaterialPack> Packs { get; } =
    [
        new(
            StepInDevPackId,
            "StepInDev",
            "Python, Робот, Черепашка, Дейв, p5, micro:bit",
            "StepInDev",
            "stepindev/"),
        new(
            ProgramsRbPackId,
            "Программы по инф-ке РБ 2026/2027",
            "6–11 классы (базовый и повышенный уровень)",
            "Программы по инф-ке РБ 2026-2027",
            "programs-rb/")
    ];

    public static IReadOnlyList<MaterialSelection> DefaultSelections { get; } =
        [MaterialSelection.BuiltIn(StepInDevPackId)];

    public static bool TryGetPack(string? id, [NotNullWhen(true)] out BuiltInMaterialPack? pack)
    {
        var trimmed = id?.Trim() ?? string.Empty;
        pack = Packs.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, trimmed, StringComparison.OrdinalIgnoreCase));
        return pack is not null;
    }

    /// <summary>File names inside the pack, without the virtual folder prefix.</summary>
    public static IReadOnlyList<string> ListFiles(BuiltInMaterialPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        return Entries.Value.Keys
            .Where(entryName => entryName.StartsWith(pack.ArchivePrefix, StringComparison.OrdinalIgnoreCase))
            .Select(entryName => entryName[pack.ArchivePrefix.Length..])
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
    }

    public static int CountFiles(BuiltInMaterialPack pack) => ListFiles(pack).Count;

    /// <summary>Opens one pack file (matched by bare file name) as a readable stream.</summary>
    public static Stream? OpenFile(BuiltInMaterialPack pack, string fileName)
    {
        ArgumentNullException.ThrowIfNull(pack);
        if (!TryGetEntryName(pack, fileName, out var entryName))
        {
            return null;
        }

        return new MemoryStream(Entries.Value[entryName!], writable: false);
    }

    public static bool TryGetPackFileName(
        BuiltInMaterialPack pack,
        string fileName,
        out string? actualFileName)
    {
        ArgumentNullException.ThrowIfNull(pack);
        var trimmed = (fileName ?? string.Empty).Trim().Replace('\\', '/');
        actualFileName = ListFiles(pack).FirstOrDefault(candidate =>
            string.Equals(candidate, trimmed, StringComparison.OrdinalIgnoreCase));
        return actualFileName is not null;
    }

    private static bool TryGetEntryName(BuiltInMaterialPack pack, string fileName, out string? entryName)
    {
        entryName = null;
        if (!TryGetPackFileName(pack, fileName, out var actual))
        {
            return false;
        }

        var wanted = pack.ArchivePrefix + actual;
        // Resolve the exact stored key casing (archive prefixes are lower-case in the zip).
        entryName = Entries.Value.Keys.FirstOrDefault(key =>
            string.Equals(key, wanted, StringComparison.OrdinalIgnoreCase));
        return entryName is not null;
    }

    private static Dictionary<string, byte[]> LoadEntries()
    {
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var assembly = typeof(BuiltInMaterialCatalog).Assembly;
        using var resource = assembly.GetManifestResourceStream(ManifestResourceName);
        if (resource is null)
        {
            // A missing embedded archive is a packaging bug: fail fast instead
            // of silently showing empty packs at runtime.
            throw new InvalidOperationException(
                $"Встроенный архив материалов не найден в сборке: {ManifestResourceName}");
        }

        using var archive = new ZipArchive(resource, ZipArchiveMode.Read, leaveOpen: false);
        foreach (var entry in archive.Entries)
        {
            if (entry.Name.Length == 0)
            {
                continue;
            }

            using var stream = entry.Open();
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            result[entry.FullName.Replace('\\', '/')] = copy.ToArray();
        }

        return result;
    }
}
