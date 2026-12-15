using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Llm;

/// <summary>Builds and validates the mounts of a <see cref="CompositeMaterialFileSystem"/>.</summary>
internal static class MaterialMountFactory
{
    internal static MaterialMount CreateMount(
        MaterialSelection selection,
        bool sole,
        HashSet<string> usedRootSegments)
    {
        var value = selection.Value?.Trim() ?? string.Empty;
        return selection.Kind switch
        {
            MaterialSelectionKind.BuiltInPack => CreateBuiltInMount(value, usedRootSegments),
            MaterialSelectionKind.Folder => CreateFolderMount(value, sole, usedRootSegments),
            MaterialSelectionKind.File => CreateFileMount(value, usedRootSegments),
            _ => throw new QuizGenerationException($"Неподдерживаемый материал: {value}")
        };
    }

    private static MaterialMount CreateBuiltInMount(string packId, HashSet<string> usedRootSegments)
    {
        if (!BuiltInMaterialCatalog.TryGetPack(packId, out var pack))
        {
            throw new QuizGenerationException($"Встроенный материал «{packId}» не найден.");
        }

        return new MaterialMount
        {
            Kind = MaterialSelectionKind.BuiltInPack,
            Prefix = UniqueSegment(pack.VirtualFolderName, usedRootSegments),
            Pack = pack
        };
    }

    private static MaterialMount CreateFolderMount(string path, bool sole, HashSet<string> usedRootSegments)
    {
        if (!Directory.Exists(path))
        {
            throw new QuizGenerationException($"Папка с материалами не найдена: {path}");
        }

        return new MaterialMount
        {
            Kind = MaterialSelectionKind.Folder,
            Prefix = sole ? string.Empty : UniqueSegment(FolderSegmentName(path), usedRootSegments),
            Scanner = new MaterialFolderFileScanner(path)
        };
    }

    private static MaterialMount CreateFileMount(string path, HashSet<string> usedRootSegments)
    {
        if (!File.Exists(path))
        {
            throw new QuizGenerationException($"Файл с материалами не найден: {path}");
        }

        if (!MaterialFolderFileScanner.IsAllowedTextFile(path))
        {
            throw new QuizGenerationException(
                $"Файл с материалами «{Path.GetFileName(path)}» не является текстовым.");
        }

        return new MaterialMount
        {
            Kind = MaterialSelectionKind.File,
            Prefix = UniqueFileName(Path.GetFileName(path), usedRootSegments),
            DiskPath = Path.GetFullPath(path)
        };
    }

    private static string FolderSegmentName(string path)
    {
        var fullPath = Path.GetFullPath(path.Trim()).TrimEnd('/', '\\');
        var name = Path.GetFileName(fullPath);
        return string.IsNullOrWhiteSpace(name) || name is "." or ".." ? "Материалы" : name;
    }

    private static string UniqueSegment(string baseName, HashSet<string> used)
    {
        var candidate = baseName;
        var suffix = 2;
        while (!used.Add(candidate))
        {
            candidate = $"{baseName} ({suffix})";
            suffix++;
        }

        return candidate;
    }

    private static string UniqueFileName(string fileName, HashSet<string> used)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        var candidate = fileName;
        var suffix = 2;
        while (!used.Add(candidate))
        {
            candidate = $"{stem} ({suffix}){extension}";
            suffix++;
        }

        return candidate;
    }
}

internal sealed class MaterialMount
{
    public required MaterialSelectionKind Kind { get; init; }

    /// <summary>Virtual root segment; empty only for a sole custom-folder mount.</summary>
    public required string Prefix { get; init; }

    public MaterialFolderFileScanner? Scanner { get; init; }

    public BuiltInMaterialPack? Pack { get; init; }

    public string? DiskPath { get; init; }
}
