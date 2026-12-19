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
    private readonly List<MaterialMount> _mounts;

    public CompositeMaterialFileSystem(IReadOnlyList<MaterialSelection> selections)
    {
        ArgumentNullException.ThrowIfNull(selections);
        _mounts = [];
        var usedRootSegments = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sole = selections.Count == 1;
        foreach (var selection in selections)
        {
            _mounts.Add(MaterialMountFactory.CreateMount(selection, sole, usedRootSegments));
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
        var files = EnumerateFilesUnder(MaterialEntry.Directory(string.Empty))
            .Take(maxFiles + 1)
            .ToList();
        if (files.Count == 0 || files.Count > maxFiles)
        {
            return null;
        }

        var paths = new List<string>();
        var totalChars = 0;
        foreach (var file in files)
        {
            var line = MaterialLineCounter.FormatInlineFileLine(
                file.VirtualPath,
                MaterialLineCounter.CountLines(file));
            var addedChars = paths.Count == 0 ? line.Length : line.Length + 1;
            if (totalChars + addedChars > maxChars)
            {
                return null;
            }

            paths.Add(line);
            totalChars += addedChars;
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
        MaterialMount mount,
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
        MaterialMount mount,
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

        var joined = string.Join("/", inner);
        if (BuiltInMaterialCatalog.TryGetPackFileName(mount.Pack!, joined, out var actual))
        {
            if (requireDirectory)
            {
                error = "Path is not a directory.";
                return false;
            }

            entry = CreateBuiltInEntry(mount, actual!);
            return true;
        }

        if (BuiltInMaterialCatalog.ListFiles(mount.Pack!)
            .Any(fileName => fileName.StartsWith(joined + "/", StringComparison.OrdinalIgnoreCase)))
        {
            entry = MaterialEntry.Directory(MaterialVirtualPath.Join(mount.Prefix, joined));
            return true;
        }

        error = NotFoundError(requireDirectory);
        return false;
    }

    private static bool ResolveFolderMount(
        MaterialMount mount,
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

    private static IEnumerable<IMaterialEntry> EnumerateMount(MaterialMount mount, string[] inner)
    {
        return mount.Kind switch
        {
            MaterialSelectionKind.Folder => EnumerateFolderMount(mount, inner),
            MaterialSelectionKind.BuiltInPack => EnumerateBuiltInMount(mount, inner),
            _ => [CreateFileEntry(mount)]
        };
    }

    private static IEnumerable<IMaterialEntry> EnumerateFolderMount(MaterialMount mount, string[] inner)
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

    private static IEnumerable<IMaterialEntry> EnumerateBuiltInMount(MaterialMount mount, string[] inner)
    {
        if (inner.Length == 0)
        {
            foreach (var fileName in BuiltInMaterialCatalog.ListFiles(mount.Pack!))
            {
                yield return CreateBuiltInEntry(mount, fileName);
            }

            yield break;
        }

        var joined = string.Join("/", inner);
        if (BuiltInMaterialCatalog.TryGetPackFileName(mount.Pack!, joined, out var actual))
        {
            yield return CreateBuiltInEntry(mount, actual!);
            yield break;
        }

        foreach (var fileName in BuiltInMaterialCatalog.ListFiles(mount.Pack!)
            .Where(name => name.StartsWith(joined + "/", StringComparison.OrdinalIgnoreCase)))
        {
            yield return CreateBuiltInEntry(mount, fileName);
        }
    }

    private static string NotFoundError(bool requireDirectory) =>
        requireDirectory ? "Path is not a directory." : "Path not found.";

    private MaterialMount? FindPrefixedMount(string firstSegment) =>
        _mounts.FirstOrDefault(m =>
            m.Kind != MaterialSelectionKind.File
            && m.Prefix.Length > 0
            && MaterialVirtualPath.SegmentEquals(m.Prefix, firstSegment));

    private MaterialMount? FindRootFolderMount() =>
        _mounts.FirstOrDefault(m =>
            m.Kind == MaterialSelectionKind.Folder && m.Prefix.Length == 0);

    private static MaterialEntry CreateFileEntry(MaterialMount mount) =>
        MaterialEntry.DiskFile(mount.Prefix, mount.DiskPath!);

    private static MaterialEntry CreateBuiltInEntry(MaterialMount mount, string actualFileName)
    {
        var virtualPath = MaterialVirtualPath.Join(mount.Prefix, actualFileName);
        return new MaterialEntry(
            virtualPath,
            actualFileName.Split('/')[^1],
            isDirectory: false,
            () => BuiltInMaterialCatalog.OpenFile(mount.Pack!, actualFileName)
                ?? throw new IOException($"Built-in material file not found: {actualFileName}"));
    }

    private static MaterialEntry CreateFolderEntry(MaterialMount mount, string fullPath)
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

}
