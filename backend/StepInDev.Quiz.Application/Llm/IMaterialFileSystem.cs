namespace StepInDev.Quiz.Application.Llm;

/// <summary>One virtual file or directory visible to the material tools.</summary>
internal interface IMaterialEntry
{
    string VirtualPath { get; }

    string Name { get; }

    bool IsDirectory { get; }

    /// <summary>Root AGENTS.md of a custom folder: fed to the prompt, never to the tools.</summary>
    bool IsHiddenFromTools { get; }

    /// <summary>Backing disk path for folder/file mounts; null for built-in zip entries.</summary>
    string? DiskPath { get; }

    Stream OpenRead();
}

internal sealed class MaterialEntry : IMaterialEntry
{
    private readonly Func<Stream> _openRead;

    public MaterialEntry(
        string virtualPath,
        string name,
        bool isDirectory,
        Func<Stream> openRead,
        bool isHiddenFromTools = false,
        string? diskPath = null)
    {
        VirtualPath = virtualPath;
        Name = name;
        IsDirectory = isDirectory;
        _openRead = openRead;
        IsHiddenFromTools = isHiddenFromTools;
        DiskPath = diskPath;
    }

    public string VirtualPath { get; }

    public string Name { get; }

    public bool IsDirectory { get; }

    public bool IsHiddenFromTools { get; }

    public string? DiskPath { get; }

    public Stream OpenRead() => _openRead();

    public static MaterialEntry Directory(string virtualPath, string? diskPath = null)
    {
        var name = virtualPath.Length == 0 ? string.Empty : virtualPath.Split('/')[^1];
        return new MaterialEntry(
            virtualPath,
            name,
            isDirectory: true,
            static () => throw new InvalidOperationException("A directory has no stream."),
            diskPath: diskPath);
    }

    public static MaterialEntry DiskFile(string virtualPath, string diskPath, bool isHiddenFromTools = false)
    {
        // Name is the virtual (possibly disambiguated) file name, not the disk
        // one, so glob matching sees e.g. "notes (2).md" as mounted.
        return new MaterialEntry(
            virtualPath,
            virtualPath.Split('/')[^1],
            isDirectory: false,
            () => File.OpenRead(diskPath),
            isHiddenFromTools,
            diskPath);
    }
}

/// <summary>
/// Virtual file system behind <see cref="MaterialFolderTools"/>: a single custom
/// folder, or a composite mount of built-in packs, custom folders, and files.
/// </summary>
internal interface IMaterialFileSystem
{
    string? ReadRootAgentsFile();

    string ListFiles(string? relativePath);

    string? TryBuildInlineFileList(int maxFiles, int maxChars);

    bool TryResolveVirtual(
        string? relativePath,
        bool requireDirectory,
        out IMaterialEntry? entry,
        out string error);

    IEnumerable<IMaterialEntry> EnumerateFilesUnder(IMaterialEntry entry);

    bool IsAllowedTextFile(IMaterialEntry entry);
}

internal static class MaterialVirtualPath
{
    /// <summary>
    /// Splits a tool-supplied relative path into clean segments.
    /// Returns null (with <paramref name="error"/> set) for rooted or escaping paths.
    /// </summary>
    public static string[]? TryNormalizeSegments(string? relativePath, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return [];
        }

        // Backslash-rooted paths are only recognized as rooted on Windows;
        // reject leading separators of either kind on every platform.
        if (Path.IsPathRooted(relativePath)
            || relativePath.StartsWith('/') || relativePath.StartsWith('\\'))
        {
            error = "Path must be relative to the materials folder.";
            return null;
        }

        var segments = new List<string>();
        foreach (var segment in relativePath.Replace('\\', '/').Split('/'))
        {
            if (segment is "..")
            {
                error = "Path is outside the materials folder.";
                return null;
            }

            if (segment.Length == 0 || segment == ".")
            {
                continue;
            }

            segments.Add(segment);
        }

        return [.. segments];
    }

    public static bool SegmentEquals(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    public static string Join(string prefix, string rest)
    {
        if (prefix.Length == 0)
        {
            return rest;
        }

        return rest.Length == 0 ? prefix : $"{prefix}/{rest}";
    }
}
