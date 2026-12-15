using System.Text;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Llm;

/// <summary>
/// Mounts built-in packs, custom folders, and custom files under one virtual
/// root for the material tools. Built-in packs always live under their virtual
/// folder name; a custom folder mounts at the root only when it is the sole
/// selection, otherwise under a unique folder-name segment; custom files sit
/// at the root under their (disambiguated) file name.
/// </summary>
internal sealed class CompositeMaterialFileSystem : IMaterialFileSystem
{
    private readonly List<Mount> _mounts;

    public CompositeMaterialFileSystem(IReadOnlyList<MaterialSelection> selections)
    {
        ArgumentNullException.ThrowIfNull(selections);
        _mounts = [];
        var usedRootSegments = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sole = selections.Count == 1;
        foreach (var selection in selections)
        {
            _mounts.Add(CreateMount(selection, sole, usedRootSegments));
        }
    }

    public string? ReadRootAgentsFile()
    {
        var parts = new List<string>();
        foreach (var mount in _mounts)
        {
            if (mount.Kind != MaterialSelectionKind.Folder)
            {
                continue;
            }

            var text = mount.Scanner!.ReadRootAgentsFile();
            if (!string.IsNullOrWhiteSpace(text))
            {
                parts.Add(text.Trim());
            }
        }

        if (parts.Count == 0)
        {
            return null;
        }

        var combined = string.Join("\n\n", parts);
        if (Encoding.UTF8.GetByteCount(combined) > MaterialFolderTools.MaxAgentsFileBytes)
        {
            throw new QuizGenerationException("Файлы AGENTS.md в папках с материалами больше 32 КБ.");
        }

        return combined;
    }

    public string ListFiles(string? relativePath)
    {
        if (!TryResolveVirtual(relativePath, requireDirectory: true, out var entry, out var error))
        {
            return error;
        }

        var all = EnumerateFilesUnder(entry!)
            .Select(file => file.VirtualPath)
            .Take(MaterialFolderTools.MaxListedFiles + 1)
            .ToList();
        var truncated = all.Count > MaterialFolderTools.MaxListedFiles;
        var lines = truncated ? all[..MaterialFolderTools.MaxListedFiles] : all;

        if (lines.Count == 0)
        {
            return "(no text files found)";
        }

        if (truncated)
        {
            lines.Add($"(truncated at {MaterialFolderTools.MaxListedFiles} files)");
        }

        return string.Join('\n', lines);
    }

    public string? TryBuildInlineFileList(int maxFiles, int maxChars)
    {
        var paths = EnumerateFilesUnder(MaterialEntry.Directory(string.Empty))
            .Select(file => file.VirtualPath)
            .Take(maxFiles + 1)
            .ToList();
        if (paths.Count == 0 || paths.Count > maxFiles)
        {
            return null;
        }

        var totalChars = paths.Sum(path => path.Length) + paths.Count - 1;
        if (totalChars > maxChars)
        {
            return null;
        }

        paths.Sort(StringComparer.Ordinal);
        return string.Join('\n', paths);
    }

    public bool TryResolveVirtual(
        string? relativePath,
        bool requireDirectory,
        out IMaterialEntry? entry,
        out string error)
    {
        entry = null;
        var segments = MaterialVirtualPath.TryNormalizeSegments(relativePath, out error);
        if (segments is null)
        {
            return false;
        }

        if (segments.Length == 0)
        {
            entry = MaterialEntry.Directory(string.Empty);
            error = string.Empty;
            return true;
        }

        if (TryResolveFileMount(segments, requireDirectory, out entry, out error))
        {
            return entry is not null;
        }

        var prefixed = FindPrefixedMount(segments[0]);
        if (prefixed is not null)
        {
            return ResolveInMount(prefixed, segments[1..], requireDirectory, out entry, out error);
        }

        var rootFolder = FindRootFolderMount();
        if (rootFolder is not null)
        {
            return ResolveFolderMount(rootFolder, segments, requireDirectory, out entry, out error);
        }

        error = NotFoundError(requireDirectory);
        return false;
    }

    public IEnumerable<IMaterialEntry> EnumerateFilesUnder(IMaterialEntry entry)
    {
        if (!entry.IsDirectory)
        {
            yield return entry;
            yield break;
        }

        var segments = entry.VirtualPath.Length == 0 ? [] : entry.VirtualPath.Split('/');
        if (segments.Length == 0)
        {
            foreach (var mount in _mounts)
            {
                foreach (var file in EnumerateMount(mount, []))
                {
                    yield return file;
                }
            }

            yield break;
        }

        var prefixed = FindPrefixedMount(segments[0]);
        if (prefixed is not null)
        {
            foreach (var file in EnumerateMount(prefixed, segments[1..]))
            {
                yield return file;
            }

            yield break;
        }

        var rootFolder = FindRootFolderMount();
        if (rootFolder is not null)
        {
            foreach (var file in EnumerateMount(rootFolder, segments))
            {
                yield return file;
            }
        }
    }

    public bool IsAllowedTextFile(IMaterialEntry entry) =>
        entry.DiskPath is not null
            ? MaterialFolderFileScanner.IsAllowedTextFile(entry.DiskPath)
            : MaterialFolderFileScanner.HasAllowedExtension(entry.VirtualPath);

    private bool TryResolveFileMount(
        string[] segments,
        bool requireDirectory,
        out IMaterialEntry? entry,
        out string error)
    {
        entry = null;
        error = string.Empty;
        var mount = _mounts.FirstOrDefault(m =>
            m.Kind == MaterialSelectionKind.File
            && MaterialVirtualPath.SegmentEquals(m.Prefix, segments[0]));
        if (mount is null)
        {
            return false;
        }

        if (segments.Length == 1)
        {
            if (requireDirectory)
            {
                error = "Path is not a directory.";
                return true;
            }

            entry = CreateFileEntry(mount);
            return true;
        }

        error = NotFoundError(requireDirectory);
        return true;
    }

    private static bool ResolveInMount(
        Mount mount,
        string[] inner,
        bool requireDirectory,
        out IMaterialEntry? entry,
        out string error)
    {
        return mount.Kind == MaterialSelectionKind.Folder
            ? ResolveFolderMount(mount, inner, requireDirectory, out entry, out error)
            : ResolveBuiltInMount(mount, inner, requireDirectory, out entry, out error);
    }

    private static bool ResolveBuiltInMount(
        Mount mount,
        string[] inner,
        bool requireDirectory,
        out IMaterialEntry? entry,
        out string error)
    {
        entry = null;
        error = string.Empty;
        if (inner.Length == 0)
        {
            entry = MaterialEntry.Directory(mount.Prefix);
            return true;
        }

        if (inner.Length == 1
            && BuiltInMaterialCatalog.TryGetPackFileName(mount.Pack!, inner[0], out var actual))
        {
            if (requireDirectory)
            {
                error = "Path is not a directory.";
                return false;
            }

            entry = CreateBuiltInEntry(mount, actual!);
            return true;
        }

        error = NotFoundError(requireDirectory);
        return false;
    }

    private static bool ResolveFolderMount(
        Mount mount,
        string[] inner,
        bool requireDirectory,
        out IMaterialEntry? entry,
        out string error)
    {
        entry = null;
        var relative = inner.Length == 0 ? null : string.Join("/", inner);
        if (!mount.Scanner!.TryResolveStart(relative, requireDirectory, out var fullPath, out error))
        {
            return false;
        }

        entry = CreateFolderEntry(mount, fullPath);
        error = string.Empty;
        return true;
    }

    private static IEnumerable<IMaterialEntry> EnumerateMount(Mount mount, string[] inner)
    {
        return mount.Kind switch
        {
            MaterialSelectionKind.Folder => EnumerateFolderMount(mount, inner),
            MaterialSelectionKind.BuiltInPack => EnumerateBuiltInMount(mount, inner),
            _ => [CreateFileEntry(mount)]
        };
    }

    private static IEnumerable<IMaterialEntry> EnumerateFolderMount(Mount mount, string[] inner)
    {
        var relative = inner.Length == 0 ? null : string.Join("/", inner);
        if (!mount.Scanner!.TryResolveStart(relative, requireDirectory: true, out var start, out _))
        {
            yield break;
        }

        foreach (var file in mount.Scanner.EnumerateMaterialFiles(start))
        {
            yield return CreateFolderEntry(mount, file);
        }
    }

    private static IEnumerable<IMaterialEntry> EnumerateBuiltInMount(Mount mount, string[] inner)
    {
        if (inner.Length == 0)
        {
            foreach (var fileName in BuiltInMaterialCatalog.ListFiles(mount.Pack!))
            {
                yield return CreateBuiltInEntry(mount, fileName);
            }
        }
        else if (inner.Length == 1
            && BuiltInMaterialCatalog.TryGetPackFileName(mount.Pack!, inner[0], out var actual))
        {
            yield return CreateBuiltInEntry(mount, actual!);
        }
    }

    private static string NotFoundError(bool requireDirectory) =>
        requireDirectory ? "Path is not a directory." : "Path not found.";

    private Mount? FindPrefixedMount(string firstSegment) =>
        _mounts.FirstOrDefault(m =>
            m.Kind != MaterialSelectionKind.File
            && m.Prefix.Length > 0
            && MaterialVirtualPath.SegmentEquals(m.Prefix, firstSegment));

    private Mount? FindRootFolderMount() =>
        _mounts.FirstOrDefault(m =>
            m.Kind == MaterialSelectionKind.Folder && m.Prefix.Length == 0);

    private static MaterialEntry CreateFileEntry(Mount mount) =>
        MaterialEntry.DiskFile(mount.Prefix, mount.DiskPath!);

    private static MaterialEntry CreateBuiltInEntry(Mount mount, string actualFileName)
    {
        var virtualPath = MaterialVirtualPath.Join(mount.Prefix, actualFileName);
        return new MaterialEntry(
            virtualPath,
            actualFileName,
            isDirectory: false,
            () => BuiltInMaterialCatalog.OpenFile(mount.Pack!, actualFileName)
                ?? throw new IOException($"Built-in material file not found: {actualFileName}"));
    }

    private static MaterialEntry CreateFolderEntry(Mount mount, string fullPath)
    {
        var relative = mount.Scanner!.ToRelativePath(fullPath);
        var virtualPath = relative == "."
            ? mount.Prefix
            : MaterialVirtualPath.Join(mount.Prefix, relative);
        if (Directory.Exists(fullPath))
        {
            return MaterialEntry.Directory(virtualPath, fullPath);
        }

        return MaterialEntry.DiskFile(
            virtualPath,
            fullPath,
            isHiddenFromTools: mount.Scanner.IsRootAgentsFile(fullPath));
    }

    private static Mount CreateMount(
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

    private static Mount CreateBuiltInMount(string packId, HashSet<string> usedRootSegments)
    {
        if (!BuiltInMaterialCatalog.TryGetPack(packId, out var pack))
        {
            throw new QuizGenerationException($"Встроенный материал «{packId}» не найден.");
        }

        return new Mount
        {
            Kind = MaterialSelectionKind.BuiltInPack,
            Prefix = UniqueSegment(pack.VirtualFolderName, usedRootSegments),
            Pack = pack
        };
    }

    private static Mount CreateFolderMount(string path, bool sole, HashSet<string> usedRootSegments)
    {
        if (!Directory.Exists(path))
        {
            throw new QuizGenerationException($"Папка с материалами не найдена: {path}");
        }

        return new Mount
        {
            Kind = MaterialSelectionKind.Folder,
            Prefix = sole ? string.Empty : UniqueSegment(FolderSegmentName(path), usedRootSegments),
            Scanner = new MaterialFolderFileScanner(path)
        };
    }

    private static Mount CreateFileMount(string path, HashSet<string> usedRootSegments)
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

        return new Mount
        {
            Kind = MaterialSelectionKind.File,
            Prefix = UniqueFileName(Path.GetFileName(path), usedRootSegments),
            DiskPath = Path.GetFullPath(path)
        };
    }

    private static string FolderSegmentName(string path)
    {
        var trimmed = path.Trim().TrimEnd('/', '\\');
        var name = Path.GetFileName(trimmed);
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

    private sealed class Mount
    {
        public required MaterialSelectionKind Kind { get; init; }

        /// <summary>Virtual root segment; empty only for a sole custom-folder mount.</summary>
        public required string Prefix { get; init; }

        public MaterialFolderFileScanner? Scanner { get; init; }

        public BuiltInMaterialPack? Pack { get; init; }

        public string? DiskPath { get; init; }
    }
}
