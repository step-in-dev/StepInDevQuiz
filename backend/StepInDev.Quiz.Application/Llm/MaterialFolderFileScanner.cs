using System.Text;
using System.Text.RegularExpressions;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Llm;

internal sealed class MaterialFolderFileScanner
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".md",
        ".txt",
        ".csv",
        ".tsv",
        ".json",
        ".html",
        ".htm",
        ".xml",
        ".rst",
        ".tex",
        ".yaml",
        ".yml"
    };

    /// <summary>Supported material file extensions, dot included (desktop file-picker filter).</summary>
    public static IReadOnlyList<string> AllowedTextExtensions { get; } = [.. AllowedExtensions];

    public static bool HasAllowedExtension(string path) =>
        AllowedExtensions.Contains(Path.GetExtension(path));

    private static readonly HashSet<string> SkippedDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git",
        "node_modules",
        "bin",
        "obj"
    };

    private readonly string _rootPath;
    private readonly string _rootCanonical;
    private readonly StringComparison _pathComparison;

    public MaterialFolderFileScanner(string rootPath)
    {
        _rootPath = Path.GetFullPath(rootPath);
        _rootCanonical = CanonicalPath(_rootPath);
        _pathComparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
    }

    public string? ReadRootAgentsFile()
    {
        var path = Path.Combine(_rootPath, MaterialFolderTools.AgentsFileName);
        if (!File.Exists(path))
        {
            return null;
        }

        if (!IsInsideRoot(path))
        {
            throw new QuizGenerationException("Файл AGENTS.md находится вне папки с материалами.");
        }

        try
        {
            var length = new FileInfo(path).Length;
            if (length > MaterialFolderTools.MaxAgentsFileBytes)
            {
                throw new QuizGenerationException(
                    "Файл AGENTS.md в папке с материалами больше 32 КБ.");
            }

            var text = File.ReadAllText(path, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false));
            if (Encoding.UTF8.GetByteCount(text) > MaterialFolderTools.MaxAgentsFileBytes)
            {
                throw new QuizGenerationException(
                    "Файл AGENTS.md в папке с материалами больше 32 КБ.");
            }

            var trimmed = text.Trim();
            return trimmed.Length == 0 ? null : trimmed;
        }
        catch (IOException ex)
        {
            throw new QuizGenerationException("Не удалось прочитать AGENTS.md в папке с материалами.", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new QuizGenerationException("Не удалось прочитать AGENTS.md в папке с материалами.", ex);
        }
    }

    public string ListFiles(string? relativePath)
    {
        if (!TryResolveStart(relativePath, requireDirectory: true, out var start, out var error))
        {
            return error;
        }

        var lines = new List<string>();
        var truncated = false;
        foreach (var file in EnumerateMaterialFiles(start))
        {
            if (lines.Count >= MaterialFolderTools.MaxListedFiles)
            {
                truncated = true;
                break;
            }

            lines.Add(ToRelativePath(file));
        }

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
        var paths = new List<string>();
        var totalChars = 0;
        foreach (var file in EnumerateMaterialFiles(_rootPath))
        {
            var relative = ToRelativePath(file);
            var line = MaterialLineCounter.FormatInlineFileLine(relative, CountFileLines(file));
            var addedChars = paths.Count == 0 ? line.Length : line.Length + 1;
            if (paths.Count + 1 > maxFiles || totalChars + addedChars > maxChars)
            {
                return null;
            }

            paths.Add(line);
            totalChars += addedChars;
        }

        if (paths.Count == 0)
        {
            return null;
        }

        paths.Sort(StringComparer.Ordinal);
        return string.Join('\n', paths);
    }

    public bool TryResolveStart(string? relativePath, bool requireDirectory, out string fullPath, out string error)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            fullPath = _rootPath;
            error = string.Empty;
            return true;
        }

        if (!TryResolveInsideRoot(relativePath, out fullPath, out error))
        {
            return false;
        }

        if (requireDirectory)
        {
            if (!Directory.Exists(fullPath))
            {
                error = "Path is not a directory.";
                return false;
            }

            return true;
        }

        if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
        {
            error = "Path not found.";
            return false;
        }

        return true;
    }

    public bool TryResolveInsideRoot(string relativePath, out string fullPath, out string error)
    {
        fullPath = string.Empty;
        if (Path.IsPathRooted(relativePath))
        {
            error = "Path must be relative to the materials folder.";
            return false;
        }

        var combined = Path.GetFullPath(Path.Combine(_rootPath, NormalizeRelative(relativePath)));
        if (!IsInsideRoot(combined))
        {
            error = "Path is outside the materials folder.";
            return false;
        }

        fullPath = combined;
        error = string.Empty;
        return true;
    }

    public IEnumerable<string> EnumerateMaterialFiles(string startDirectory)
    {
        var pending = new Stack<string>();
        pending.Push(startDirectory);
        var yielded = 0;
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            if (!IsInsideRoot(directory) || IsSkippedSubdirectory(directory))
            {
                continue;
            }

            if (!TryEnqueueSubdirectories(directory, pending))
            {
                continue;
            }

            foreach (var file in TryEnumerateFiles(directory))
            {
                // One past the listing cap: callers detect truncation by
                // seeing the extra entry.
                if (yielded > MaterialFolderTools.MaxListedFiles)
                {
                    yield break;
                }

                if (!IsAllowedTextFile(file) || !IsInsideRoot(file) || IsRootAgentsFile(file))
                {
                    continue;
                }

                yielded++;
                yield return file;
            }
        }
    }

    public string ToRelativePath(string fullPath)
    {
        var relative = Path.GetRelativePath(_rootPath, fullPath);
        return relative.Replace('\\', '/');
    }

    public bool IsRootAgentsFile(string fullPath)
    {
        var relative = ToRelativePath(fullPath).TrimEnd('/');
        return relative.Equals(MaterialFolderTools.AgentsFileName, _pathComparison);
    }

    private static int CountFileLines(string fullPath)
    {
        try
        {
            using var stream = File.OpenRead(fullPath);
            return MaterialLineCounter.CountLines(stream);
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    public static bool IsAllowedTextFile(string fullPath)
    {
        var extension = Path.GetExtension(fullPath);
        if (!AllowedExtensions.Contains(extension))
        {
            return false;
        }

        try
        {
            using var stream = File.OpenRead(fullPath);
            var buffer = new byte[512];
            var read = stream.Read(buffer, 0, buffer.Length);
            return buffer.AsSpan(0, read).IndexOf((byte)0) < 0;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static bool MatchesGlob(string relativePath, string fileName, string? glob)
    {
        if (string.IsNullOrWhiteSpace(glob) || glob == "*")
        {
            return true;
        }

        return GlobIsMatch(fileName, glob) || GlobIsMatch(relativePath.Replace('\\', '/'), glob);
    }

    private bool TryEnqueueSubdirectories(string directory, Stack<string> pending)
    {
        if (!TryEnumerateDirectories(directory, out var subdirectories))
        {
            return false;
        }

        foreach (var subdirectory in subdirectories
            .Where(sub => !ShouldSkipDirectory(Path.GetFileName(sub)) && IsInsideRoot(sub)))
        {
            pending.Push(subdirectory);
        }

        return true;
    }

    private static bool TryEnumerateDirectories(string directory, out IEnumerable<string> subdirectories)
    {
        try
        {
            subdirectories = Directory.EnumerateDirectories(directory);
            return true;
        }
        catch (IOException)
        {
            subdirectories = [];
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            subdirectories = [];
            return false;
        }
    }

    private static IEnumerable<string> TryEnumerateFiles(string directory)
    {
        try
        {
            return Directory.EnumerateFiles(directory);
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }
    }

    private bool IsInsideRoot(string path)
    {
        var canonical = CanonicalPath(path);
        if (canonical.Equals(_rootCanonical, _pathComparison))
        {
            return true;
        }

        var prefix = _rootCanonical.EndsWith(Path.DirectorySeparatorChar)
            ? _rootCanonical
            : _rootCanonical + Path.DirectorySeparatorChar;
        return canonical.StartsWith(prefix, _pathComparison);
    }

    private bool IsSkippedSubdirectory(string directory)
    {
        if (directory.Equals(_rootPath, _pathComparison))
        {
            return false;
        }

        return ShouldSkipDirectory(Path.GetFileName(directory));
    }

    private static bool ShouldSkipDirectory(string name)
    {
        return string.IsNullOrEmpty(name) || SkippedDirectoryNames.Contains(name);
    }

    private static string NormalizeRelative(string relativePath)
    {
        return relativePath.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
    }

    private static string CanonicalPath(string path)
    {
        var full = Path.GetFullPath(path);
        FileSystemInfo info;
        if (File.Exists(full))
        {
            info = new FileInfo(full);
        }
        else if (Directory.Exists(full))
        {
            info = new DirectoryInfo(full);
        }
        else
        {
            return full;
        }

        try
        {
            var target = info.ResolveLinkTarget(returnFinalTarget: true);
            if (target is not null)
            {
                return Path.GetFullPath(target.FullName);
            }
        }
        catch (IOException)
        {
            return full;
        }
        catch (UnauthorizedAccessException)
        {
            return full;
        }

        return full;
    }

    private static bool GlobIsMatch(string value, string glob)
    {
        var pattern = "^" + Regex.Escape(glob).Replace("\\*", ".*", StringComparison.Ordinal).Replace("\\?", ".", StringComparison.Ordinal) + "$";
        return Regex.IsMatch(
            value,
            pattern,
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(250));
    }
}
