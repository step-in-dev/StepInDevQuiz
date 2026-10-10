using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class MaterialFolderTools : ILlmToolSession
{
    public const int MaxListedFiles = 500;
    public const int MaxGrepHits = 50;
    public const int MaxGrepSnippetChars = 300;
    public const int MaxReadBytes = 128 * 1024;
    public const int DefaultReadLineLimit = 400;
    public const int MaxAgentsFileBytes = 32 * 1024;
    public const string AgentsFileName = "AGENTS.md";
    private const char TruncationMark = '…';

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

    private static readonly HashSet<string> SkippedDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git",
        "node_modules",
        "bin",
        "obj"
    };

    private static readonly LlmToolDefinition[] ToolDefinitions =
    [
        new(
            "list_files",
            "List text files in the materials folder as relative paths.",
            """
            {
              "type": "object",
              "properties": {
                "path": {
                  "type": "string",
                  "description": "Optional subdirectory relative to the materials folder."
                }
              }
            }
            """),
        new(
            "grep",
            "Search text files for a regular expression. Each hit is path:line:column:text. … means the line was shortened. Pass line to read_file as offset and column as column, or a smaller column to include text before the match.",
            """
            {
              "type": "object",
              "properties": {
                "pattern": {
                  "type": "string",
                  "description": "Regular expression to search for."
                },
                "path": {
                  "type": "string",
                  "description": "Optional relative file or directory to search."
                },
                "glob": {
                  "type": "string",
                  "description": "Optional file name glob such as *.md."
                },
                "case_insensitive": {
                  "type": "boolean",
                  "description": "If true, match without regard to case."
                }
              },
              "required": ["pattern"]
            }
            """),
        new(
            "read_file",
            "Read a text file, a range of lines, or part of a long line from the materials folder.",
            """
            {
              "type": "object",
              "properties": {
                "path": {
                  "type": "string",
                  "description": "Relative path of the file to read."
                },
                "offset": {
                  "type": "integer",
                  "description": "1-based file line number. Use the line number from a grep hit."
                },
                "limit": {
                  "type": "integer",
                  "description": "Maximum number of lines to return."
                },
                "column": {
                  "type": "integer",
                  "description": "1-based character index on the first line. Use the column from a grep hit, or a smaller column to include text before the match."
                }
              },
              "required": ["path"]
            }
            """)
    ];

    private readonly string _rootPath;
    private readonly string _rootCanonical;
    private readonly StringComparison _pathComparison;

    public MaterialFolderTools(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        if (!Directory.Exists(rootPath))
        {
            throw new DirectoryNotFoundException(rootPath);
        }

        _rootPath = Path.GetFullPath(rootPath);
        _rootCanonical = CanonicalPath(_rootPath);
        _pathComparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
    }

    public IReadOnlyList<LlmToolDefinition> Tools => ToolDefinitions;

    public string? ReadRootAgentsFile()
    {
        var path = Path.Combine(_rootPath, AgentsFileName);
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
            if (length > MaxAgentsFileBytes)
            {
                throw new QuizGenerationException(
                    "Файл AGENTS.md в папке с материалами больше 16 КБ.");
            }

            var text = File.ReadAllText(path, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false));
            if (Encoding.UTF8.GetByteCount(text) > MaxAgentsFileBytes)
            {
                throw new QuizGenerationException(
                    "Файл AGENTS.md в папке с материалами больше 16 КБ.");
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

    public Task<string> ExecuteAsync(
        string name,
        string argumentsJson,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Execute(name, argumentsJson));
    }

    private string Execute(string name, string argumentsJson)
    {
        if (!TryParseArguments(argumentsJson, out var args, out var parseError))
        {
            return parseError;
        }

        return name switch
        {
            "list_files" => ListFiles(OptionalString(args, "path")),
            "grep" => Grep(
                OptionalString(args, "pattern"),
                OptionalString(args, "path"),
                OptionalString(args, "glob"),
                OptionalBoolean(args, "case_insensitive")),
            "read_file" => ReadFile(
                OptionalString(args, "path"),
                OptionalInt(args, "offset"),
                OptionalInt(args, "limit"),
                OptionalInt(args, "column")),
            _ => $"Unknown tool '{name}'."
        };
    }

    private string ListFiles(string? relativePath)
    {
        if (!TryResolveStart(relativePath, requireDirectory: true, out var start, out var error))
        {
            return error;
        }

        var lines = new List<string>();
        var truncated = false;
        foreach (var file in EnumerateMaterialFiles(start))
        {
            if (lines.Count >= MaxListedFiles)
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
            lines.Add($"(truncated at {MaxListedFiles} files)");
        }

        return string.Join('\n', lines);
    }

    private string Grep(string? pattern, string? relativePath, string? glob, bool caseInsensitive)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return "A pattern is required.";
        }

        Regex regex;
        try
        {
            var options = RegexOptions.CultureInvariant | RegexOptions.Multiline;
            if (caseInsensitive)
            {
                options |= RegexOptions.IgnoreCase;
            }

            regex = new Regex(pattern, options, TimeSpan.FromSeconds(1));
        }
        catch (Exception ex) when (ex is ArgumentException or RegexParseException)
        {
            return $"Invalid regular expression: {ex.Message}";
        }

        if (!TryResolveStart(relativePath, requireDirectory: false, out var start, out var error))
        {
            return error;
        }

        IEnumerable<string> files;
        if (File.Exists(start))
        {
            if (IsRootAgentsFile(start))
            {
                return "File not found.";
            }

            if (!IsAllowedTextFile(start))
            {
                return "That file is not a searchable text file.";
            }

            files = [start];
        }
        else
        {
            files = EnumerateMaterialFiles(start);
        }

        var hits = new List<string>();
        var truncated = false;
        foreach (var file in files)
        {
            if (!MatchesGlob(ToRelativePath(file), Path.GetFileName(file), glob))
            {
                continue;
            }

            try
            {
                using var reader = new StreamReader(file, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                var lineNumber = 0;
                string? line;
                while ((line = reader.ReadLine()) is not null)
                {
                    lineNumber++;
                    var match = regex.Match(line);
                    if (!match.Success)
                    {
                        continue;
                    }

                    hits.Add($"{ToRelativePath(file)}:{lineNumber}:{match.Index + 1}:{FormatGrepSnippet(line, match)}");
                    if (hits.Count >= MaxGrepHits)
                    {
                        truncated = true;
                        break;
                    }
                }
            }
            catch (RegexMatchTimeoutException)
            {
                return "The regular expression took too long to run.";
            }
            catch (IOException ex)
            {
                hits.Add($"{ToRelativePath(file)}: {ex.Message}");
            }

            if (truncated)
            {
                break;
            }
        }

        if (hits.Count == 0)
        {
            return "No matches.";
        }

        if (truncated)
        {
            hits.Add($"(truncated at {MaxGrepHits} matches)");
        }

        return string.Join('\n', hits);
    }

    private string ReadFile(string? relativePath, int? offset, int? limit, int? column)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return "A path is required.";
        }

        if (!TryResolveInsideRoot(relativePath, out var fullPath, out var error))
        {
            return error;
        }

        if (!File.Exists(fullPath) || IsRootAgentsFile(fullPath))
        {
            return "File not found.";
        }

        if (Directory.Exists(fullPath))
        {
            return "Path is a directory. Use list_files or pass a file path.";
        }

        if (!IsAllowedTextFile(fullPath))
        {
            return "That file is not a readable text file.";
        }

        var startLine = offset is > 0 ? offset.Value : 1;
        var maxLines = limit is > 0 ? Math.Min(limit.Value, DefaultReadLineLimit) : DefaultReadLineLimit;
        var startColumn = column is > 1 ? column.Value : 1;
        var relative = ToRelativePath(fullPath);

        try
        {
            using var reader = new StreamReader(fullPath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var skipped = 0;
            while (skipped < startLine - 1)
            {
                if (reader.ReadLine() is null)
                {
                    return $"{relative} has only {skipped} lines.";
                }

                skipped++;
            }

            var builder = new StringBuilder();
            var linesRead = 0;
            var bytesRead = 0;
            string? line;
            while (linesRead < maxLines && (line = reader.ReadLine()) is not null)
            {
                if (linesRead == 0 && startColumn > 1)
                {
                    if (startColumn > line.Length)
                    {
                        return $"{relative} line {startLine} has only {line.Length} characters.";
                    }

                    line = line[(startColumn - 1)..];
                }

                if (!TryAppendReadLine(builder, line, ref bytesRead, out var truncatedLine))
                {
                    break;
                }

                linesRead++;
                if (truncatedLine)
                {
                    break;
                }
            }

            var header = new StringBuilder();
            header.Append("# ").Append(relative).Append(" lines ").Append(startLine);
            if (linesRead > 0)
            {
                header.Append('-').Append(startLine + linesRead - 1);
            }

            if (startColumn > 1 && linesRead > 0)
            {
                header.Append(" from character ").Append(startColumn);
            }

            if (linesRead == 0)
            {
                header.Append('\n').Append("(empty range)");
            }

            return header.Append(builder).ToString();
        }
        catch (IOException ex)
        {
            return ex.Message;
        }
    }

    private static string FormatGrepSnippet(string line, Match match)
    {
        if (line.Length <= MaxGrepSnippetChars)
        {
            return line;
        }

        int start;
        int length;
        if (match.Length >= MaxGrepSnippetChars)
        {
            start = match.Index;
            length = Math.Min(MaxGrepSnippetChars, line.Length - start);
        }
        else
        {
            var extra = MaxGrepSnippetChars - match.Length;
            var before = extra / 2;
            start = match.Index - before;
            var end = match.Index + match.Length + extra - before;
            if (start < 0)
            {
                end -= start;
                start = 0;
            }

            if (end > line.Length)
            {
                start -= end - line.Length;
                end = line.Length;
                if (start < 0)
                {
                    start = 0;
                }
            }

            length = end - start;
        }

        var snippet = line.Substring(start, length);
        if (start > 0)
        {
            snippet = TruncationMark + snippet;
        }

        if (start + length < line.Length)
        {
            snippet += TruncationMark;
        }

        return snippet;
    }

    private static bool TryAppendReadLine(StringBuilder builder, string line, ref int bytesRead, out bool truncated)
    {
        truncated = false;
        var lineBytes = Encoding.UTF8.GetByteCount(line) + 1;
        if (bytesRead + lineBytes <= MaxReadBytes)
        {
            builder.Append('\n').Append(line);
            bytesRead += lineBytes;
            return true;
        }

        var ellipsisBytes = Encoding.UTF8.GetByteCount([TruncationMark]);
        var remaining = MaxReadBytes - bytesRead - 1 - ellipsisBytes;
        if (remaining <= 0)
        {
            return false;
        }

        var prefix = PrefixThatFits(line, remaining);
        builder.Append('\n').Append(prefix).Append(TruncationMark);
        truncated = true;
        return true;
    }

    private static string PrefixThatFits(string text, int maxUtf8Bytes)
    {
        if (maxUtf8Bytes <= 0 || text.Length == 0)
        {
            return string.Empty;
        }

        if (Encoding.UTF8.GetByteCount(text) <= maxUtf8Bytes)
        {
            return text;
        }

        var bytes = 0;
        var index = 0;
        while (index < text.Length)
        {
            var width = index < text.Length - 1 && char.IsSurrogatePair(text, index) ? 2 : 1;
            var chunkBytes = Encoding.UTF8.GetByteCount(text.AsSpan(index, width));
            if (bytes + chunkBytes > maxUtf8Bytes)
            {
                break;
            }

            bytes += chunkBytes;
            index += width;
        }

        return text[..index];
    }

    private bool TryResolveStart(string? relativePath, bool requireDirectory, out string fullPath, out string error)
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

    private bool TryResolveInsideRoot(string relativePath, out string fullPath, out string error)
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
            fullPath = string.Empty;
            return false;
        }

        fullPath = combined;
        error = string.Empty;
        return true;
    }

    private IEnumerable<string> EnumerateMaterialFiles(string startDirectory)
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

            IEnumerable<string> subdirectories;
            try
            {
                subdirectories = Directory.EnumerateDirectories(directory);
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var subdirectory in subdirectories)
            {
                if (ShouldSkipDirectory(Path.GetFileName(subdirectory)) || !IsInsideRoot(subdirectory))
                {
                    continue;
                }

                pending.Push(subdirectory);
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(directory);
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
            {
                if (yielded >= MaxListedFiles)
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

    private static bool IsAllowedTextFile(string fullPath)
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

    private string ToRelativePath(string fullPath)
    {
        var relative = Path.GetRelativePath(_rootPath, fullPath);
        return relative.Replace('\\', '/');
    }

    private bool IsRootAgentsFile(string fullPath)
    {
        var relative = ToRelativePath(fullPath).TrimEnd('/');
        return relative.Equals(AgentsFileName, _pathComparison);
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

    private static bool MatchesGlob(string relativePath, string fileName, string? glob)
    {
        if (string.IsNullOrWhiteSpace(glob) || glob == "*")
        {
            return true;
        }

        return GlobIsMatch(fileName, glob) || GlobIsMatch(relativePath.Replace('\\', '/'), glob);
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

    private static bool TryParseArguments(string argumentsJson, out JsonElement args, out string error)
    {
        if (string.IsNullOrWhiteSpace(argumentsJson))
        {
            using var empty = JsonDocument.Parse("{}");
            args = empty.RootElement.Clone();
            error = string.Empty;
            return true;
        }

        try
        {
            using var document = JsonDocument.Parse(argumentsJson);
            args = document.RootElement.Clone();
            error = string.Empty;
            return true;
        }
        catch (JsonException)
        {
            args = default;
            error = "Invalid JSON arguments.";
            return false;
        }
    }

    private static string? OptionalString(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => value.ToString()
        };
    }

    private static bool OptionalBoolean(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value))
        {
            return false;
        }

        return value.ValueKind == JsonValueKind.True
            || (value.ValueKind == JsonValueKind.String
                && bool.TryParse(value.GetString(), out var parsed)
                && parsed);
    }

    private static int? OptionalInt(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out var parsed))
        {
            return parsed;
        }

        return null;
    }
}
