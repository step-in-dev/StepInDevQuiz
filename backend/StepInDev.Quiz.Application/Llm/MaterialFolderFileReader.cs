using System.Text;
using System.Text.RegularExpressions;

namespace StepInDev.Quiz.Application.Llm;

internal static class MaterialFolderFileReader
{
    private const char TruncationMark = '…';

    public static string Grep(
        IMaterialFileSystem fileSystem,
        string? pattern,
        string? relativePath,
        string? glob,
        bool caseInsensitive)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return "A pattern is required.";
        }

        if (!TryCompileGrepRegex(pattern, caseInsensitive, out var regex, out var regexError))
        {
            return regexError;
        }

        if (!TryResolveGrepFiles(fileSystem, relativePath, out var files, out var pathError))
        {
            return pathError;
        }

        var hits = new List<string>();
        var truncated = false;
        foreach (var file in files)
        {
            if (!MaterialFolderFileScanner.MatchesGlob(file.VirtualPath, file.Name, glob))
            {
                continue;
            }

            if (!TryScanFileForGrepHits(file, regex, hits, out truncated, out var timeoutError))
            {
                return timeoutError;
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
            hits.Add($"(truncated at {MaterialFolderTools.MaxGrepHits} matches)");
        }

        return string.Join('\n', hits);
    }

    public static string ReadFile(
        IMaterialFileSystem fileSystem,
        string? relativePath,
        int? offset,
        int? limit,
        int? column)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return "A path is required.";
        }

        if (!fileSystem.TryResolveVirtual(relativePath, requireDirectory: false, out var entry, out var error))
        {
            return IsPathEscapeError(error) ? error : "File not found.";
        }

        if (entry!.IsDirectory)
        {
            return "Path is a directory. Use list_files or pass a file path.";
        }

        if (entry.IsHiddenFromTools)
        {
            return "File not found.";
        }

        if (!fileSystem.IsAllowedTextFile(entry))
        {
            return "That file is not a readable text file.";
        }

        var startLine = offset is > 0 ? offset.Value : 1;
        var maxLines = limit is > 0
            ? Math.Min(limit.Value, MaterialFolderTools.DefaultReadLineLimit)
            : MaterialFolderTools.DefaultReadLineLimit;
        var startColumn = column is > 1 ? column.Value : 1;
        var options = new ReadSliceOptions(entry.VirtualPath, startLine, maxLines, startColumn);

        try
        {
            using var reader = new StreamReader(entry.OpenRead(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            if (!TrySkipToStartLine(reader, options.RelativePath, options.StartLine, out var skipError))
            {
                return skipError;
            }

            if (!TryReadSliceLines(reader, options, out var builder, out var linesRead, out var columnError))
            {
                return columnError;
            }

            return FormatReadHeader(options, linesRead, builder);
        }
        catch (IOException ex)
        {
            return ex.Message;
        }
    }

    private static bool TryCompileGrepRegex(
        string pattern,
        bool caseInsensitive,
        out Regex regex,
        out string error)
    {
        try
        {
            var options = RegexOptions.CultureInvariant | RegexOptions.Multiline;
            if (caseInsensitive)
            {
                options |= RegexOptions.IgnoreCase;
            }

            regex = new Regex(pattern, options, TimeSpan.FromSeconds(1));
            error = string.Empty;
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or RegexParseException)
        {
            regex = null!;
            error = $"Invalid regular expression: {ex.Message}";
            return false;
        }
    }

    private static bool IsPathEscapeError(string error) =>
        error.Contains("outside", StringComparison.Ordinal)
        || error.Contains("relative", StringComparison.Ordinal);

    private static bool TryResolveGrepFiles(
        IMaterialFileSystem fileSystem,
        string? relativePath,
        out IEnumerable<IMaterialEntry> files,
        out string error)
    {
        if (!fileSystem.TryResolveVirtual(relativePath, requireDirectory: false, out var entry, out error))
        {
            files = [];
            return false;
        }

        if (entry!.IsDirectory)
        {
            files = fileSystem.EnumerateFilesUnder(entry);
            return true;
        }

        if (entry.IsHiddenFromTools)
        {
            files = [];
            error = "File not found.";
            return false;
        }

        if (!fileSystem.IsAllowedTextFile(entry))
        {
            files = [];
            error = "That file is not a searchable text file.";
            return false;
        }

        files = [entry];
        error = string.Empty;
        return true;
    }

    private static bool TryScanFileForGrepHits(
        IMaterialEntry file,
        Regex regex,
        List<string> hits,
        out bool truncated,
        out string error)
    {
        truncated = false;
        error = string.Empty;
        try
        {
            using var reader = new StreamReader(file.OpenRead(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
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

                hits.Add($"{file.VirtualPath}:{lineNumber}:{match.Index + 1}:{FormatGrepSnippet(line, match)}");
                if (hits.Count >= MaterialFolderTools.MaxGrepHits)
                {
                    truncated = true;
                    return true;
                }
            }
        }
        catch (RegexMatchTimeoutException)
        {
            error = "The regular expression took too long to run.";
            return false;
        }
        catch (IOException ex)
        {
            hits.Add($"{file.VirtualPath}: {ex.Message}");
        }

        return true;
    }

    private static string FormatGrepSnippet(string line, Match match)
    {
        if (line.Length <= MaterialFolderTools.MaxGrepSnippetChars)
        {
            return line;
        }

        int start;
        int length;
        if (match.Length >= MaterialFolderTools.MaxGrepSnippetChars)
        {
            start = match.Index;
            length = Math.Min(MaterialFolderTools.MaxGrepSnippetChars, line.Length - start);
        }
        else
        {
            var extra = MaterialFolderTools.MaxGrepSnippetChars - match.Length;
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

    private static bool TrySkipToStartLine(StreamReader reader, string relative, int startLine, out string error)
    {
        var skipped = 0;
        while (skipped < startLine - 1)
        {
            if (reader.ReadLine() is null)
            {
                error = $"{relative} has only {skipped} lines.";
                return false;
            }

            skipped++;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryReadSliceLines(
        StreamReader reader,
        ReadSliceOptions options,
        out StringBuilder builder,
        out int linesRead,
        out string error)
    {
        builder = new StringBuilder();
        linesRead = 0;
        error = string.Empty;
        var bytesRead = 0;
        string? line;
        while (linesRead < options.MaxLines && (line = reader.ReadLine()) is not null)
        {
            if (linesRead == 0 && !TrySliceStartColumn(line, options, out line, out error))
            {
                return false;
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

        return true;
    }

    private static bool TrySliceStartColumn(
        string line,
        ReadSliceOptions options,
        out string sliced,
        out string error)
    {
        if (options.StartColumn <= 1)
        {
            sliced = line;
            error = string.Empty;
            return true;
        }

        if (options.StartColumn > line.Length)
        {
            sliced = string.Empty;
            error = $"{options.RelativePath} line {options.StartLine} has only {line.Length} characters.";
            return false;
        }

        sliced = line[(options.StartColumn - 1)..];
        error = string.Empty;
        return true;
    }

    private static string FormatReadHeader(ReadSliceOptions options, int linesRead, StringBuilder builder)
    {
        var header = new StringBuilder();
        header.Append("# ").Append(options.RelativePath).Append(" lines ").Append(options.StartLine);
        if (linesRead > 0)
        {
            header.Append('-').Append(options.StartLine + linesRead - 1);
        }

        if (options.StartColumn > 1 && linesRead > 0)
        {
            header.Append(" from character ").Append(options.StartColumn);
        }

        if (linesRead == 0)
        {
            header.Append('\n').Append("(empty range)");
        }

        return header.Append(builder).ToString();
    }

    private static bool TryAppendReadLine(StringBuilder builder, string line, ref int bytesRead, out bool truncated)
    {
        truncated = false;
        var lineBytes = Encoding.UTF8.GetByteCount(line) + 1;
        if (bytesRead + lineBytes <= MaterialFolderTools.MaxReadBytes)
        {
            builder.Append('\n').Append(line);
            bytesRead += lineBytes;
            return true;
        }

        var ellipsisBytes = Encoding.UTF8.GetByteCount([TruncationMark]);
        var remaining = MaterialFolderTools.MaxReadBytes - bytesRead - 1 - ellipsisBytes;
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

    private readonly record struct ReadSliceOptions(string RelativePath, int StartLine, int MaxLines, int StartColumn);
}
