namespace StepInDev.Quiz.Application.Llm;

/// <summary>
/// Single custom folder as an <see cref="IMaterialFileSystem"/>; delegates listing,
/// inline lists, and AGENTS.md reading to <see cref="MaterialFolderFileScanner"/>
/// so <c>new MaterialFolderTools(path)</c> keeps its exact historical behavior.
/// </summary>
internal sealed class FolderMaterialFileSystem : IMaterialFileSystem
{
    private readonly MaterialFolderFileScanner _scanner;

    public FolderMaterialFileSystem(string rootPath)
    {
        _scanner = new MaterialFolderFileScanner(rootPath);
    }

    public string? ReadRootAgentsFile() => _scanner.ReadRootAgentsFile();

    public string ListFiles(string? relativePath) => _scanner.ListFiles(relativePath);

    public string? TryBuildInlineFileList(int maxFiles, int maxChars) =>
        _scanner.TryBuildInlineFileList(maxFiles, maxChars);

    public bool TryResolveVirtual(
        string? relativePath,
        bool requireDirectory,
        out IMaterialEntry? entry,
        out string error)
    {
        entry = null;
        if (!_scanner.TryResolveStart(relativePath, requireDirectory, out var fullPath, out error))
        {
            return false;
        }

        entry = CreateEntry(fullPath, _scanner.ToRelativePath(fullPath));
        error = string.Empty;
        return true;
    }

    public IEnumerable<IMaterialEntry> EnumerateFilesUnder(IMaterialEntry entry)
    {
        if (!entry.IsDirectory)
        {
            yield return entry;
            yield break;
        }

        var start = entry.DiskPath ?? throw new InvalidOperationException("Folder entry has no disk path.");
        foreach (var file in _scanner.EnumerateMaterialFiles(start))
        {
            yield return CreateEntry(file, _scanner.ToRelativePath(file));
        }
    }

    public bool IsAllowedTextFile(IMaterialEntry entry) =>
        entry.DiskPath is not null
            ? MaterialFolderFileScanner.IsAllowedTextFile(entry.DiskPath)
            : MaterialFolderFileScanner.HasAllowedExtension(entry.VirtualPath);

    private MaterialEntry CreateEntry(string fullPath, string relativePath)
    {
        var virtualPath = relativePath == "." ? string.Empty : relativePath;
        if (Directory.Exists(fullPath))
        {
            return MaterialEntry.Directory(virtualPath, fullPath);
        }

        return MaterialEntry.DiskFile(
            virtualPath,
            fullPath,
            isHiddenFromTools: _scanner.IsRootAgentsFile(fullPath));
    }
}
