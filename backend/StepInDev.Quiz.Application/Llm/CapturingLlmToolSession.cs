using System.Text;

namespace StepInDev.Quiz.Application.Llm;

internal sealed class CapturingLlmToolSession : ILlmToolSession
{
    public const int MaxCapturedChars = 10_000;
    public const int MaxDraftCapturedChars = 24_000;
    public const int MaxRecentReads = 6;

    private const string TruncatedSuffix = "\n… (truncated)";

    private readonly ILlmToolSession _inner;
    private readonly object _gate = new();
    private readonly List<CapturedRead> _excerpts = [];

    public CapturingLlmToolSession(ILlmToolSession inner)
    {
        ArgumentNullException.ThrowIfNull(inner);
        _inner = inner;
    }

    public IReadOnlyList<LlmToolDefinition> Tools => _inner.Tools;

    public async Task<string> ExecuteAsync(
        string name,
        string argumentsJson,
        CancellationToken cancellationToken)
    {
        var result = await _inner.ExecuteAsync(name, argumentsJson, cancellationToken);
        if (string.Equals(name, "read_file", StringComparison.OrdinalIgnoreCase)
            && IsSuccessfulRead(result))
        {
            RecordExcerpt(result);
        }

        return result;
    }

    public string? FormatCapturedExcerpts() =>
        FormatCapturedExcerpts(preferredPaths: null, MaxCapturedChars);

    public string? FormatCapturedExcerpts(IReadOnlyCollection<string>? preferredPaths, int maxChars = MaxCapturedChars)
    {
        List<CapturedRead> snapshot;
        lock (_gate)
        {
            if (_excerpts.Count == 0)
            {
                return null;
            }

            snapshot = [.. _excerpts];
        }

        var selected = SelectExcerpts(snapshot, preferredPaths);
        if (selected.Count == 0)
        {
            return null;
        }

        var texts = selected.Select(item => item.Excerpt).ToList();
        var contentBudget = maxChars - (texts.Count - 1) * 2;
        var totalLength = 0;
        for (var i = 0; i < texts.Count; i++)
        {
            totalLength += texts[i].Length;
        }

        if (totalLength <= contentBudget)
        {
            return string.Join("\n\n", texts);
        }

        var allocated = ComputeFairAllocations(texts, contentBudget);
        var builder = new StringBuilder(maxChars);
        for (var i = 0; i < texts.Count; i++)
        {
            if (i > 0)
            {
                builder.Append("\n\n");
            }

            var excerpt = texts[i];
            builder.Append(excerpt.Length <= allocated[i]
                ? excerpt
                : TrimExcerpt(excerpt, allocated[i]));
        }

        return builder.ToString();
    }

    private static List<CapturedRead> SelectExcerpts(
        List<CapturedRead> snapshot,
        IReadOnlyCollection<string>? preferredPaths)
    {
        if (preferredPaths is null || preferredPaths.Count == 0)
        {
            return TakeRecent(CollapseByPath(snapshot));
        }

        var preferred = preferredPaths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(NormalizePreferredPath)
            .Where(path => path.Length > 0)
            .ToList();
        if (preferred.Count == 0)
        {
            return TakeRecent(CollapseByPath(snapshot));
        }

        var filtered = snapshot
            .Where(item => preferred.Exists(path => PathMatches(item.Path, path)))
            .ToList();
        return filtered.Count > 0 ? CollapseByPath(filtered) : TakeRecent(CollapseByPath(snapshot));
    }

    private static string NormalizePreferredPath(string path)
    {
        var trimmed = path.Trim().Replace('\\', '/');
        var suffix = trimmed.LastIndexOf(" (", StringComparison.Ordinal);
        if (suffix > 0
            && trimmed.EndsWith(" lines)", StringComparison.Ordinal)
            && int.TryParse(trimmed.AsSpan(suffix + 2, trimmed.Length - suffix - 9), out _))
        {
            return trimmed[..suffix];
        }

        return trimmed;
    }

    private static List<CapturedRead> CollapseByPath(List<CapturedRead> reads)
    {
        var collapsed = new List<CapturedRead>();
        var indexByPath = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var read in reads)
        {
            var key = string.IsNullOrEmpty(read.Path)
                ? read.Excerpt
                : read.Path.Replace('\\', '/');
            if (indexByPath.TryGetValue(key, out var existing))
            {
                var previous = collapsed[existing];
                collapsed.RemoveAt(existing);
                ShiftIndexesAfterRemoval(indexByPath, existing);
                collapsed.Add(previous with { Excerpt = previous.Excerpt + "\n\n" + read.Excerpt });
                indexByPath[key] = collapsed.Count - 1;
                continue;
            }

            indexByPath[key] = collapsed.Count;
            collapsed.Add(read);
        }

        return collapsed;
    }

    private static void ShiftIndexesAfterRemoval(Dictionary<string, int> indexByPath, int removed)
    {
        foreach (var key in indexByPath.Keys.ToArray())
        {
            if (indexByPath[key] > removed)
            {
                indexByPath[key]--;
            }
        }
    }

    private static List<CapturedRead> TakeRecent(List<CapturedRead> snapshot)
    {
        if (snapshot.Count <= MaxRecentReads)
        {
            return snapshot;
        }

        return snapshot.GetRange(snapshot.Count - MaxRecentReads, MaxRecentReads);
    }

    private static bool PathMatches(string capturedPath, string preferredPath)
    {
        if (capturedPath.Length == 0 || preferredPath.Length == 0)
        {
            return false;
        }

        if (string.Equals(capturedPath, preferredPath, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return capturedPath.EndsWith("/" + preferredPath, StringComparison.OrdinalIgnoreCase)
            || preferredPath.EndsWith("/" + capturedPath, StringComparison.OrdinalIgnoreCase);
    }

    private void RecordExcerpt(string excerpt)
    {
        var path = ParsePath(excerpt);
        lock (_gate)
        {
            if (_excerpts.Exists(existing => string.Equals(existing.Excerpt, excerpt, StringComparison.Ordinal)))
            {
                return;
            }

            _excerpts.Add(new CapturedRead(path, excerpt));
        }
    }

    private static string ParsePath(string excerpt)
    {
        var headerEnd = excerpt.IndexOf('\n');
        var header = headerEnd < 0 ? excerpt : excerpt[..headerEnd];
        if (!header.StartsWith("# ", StringComparison.Ordinal))
        {
            return string.Empty;
        }

        var rest = header[2..];
        var linesAt = rest.LastIndexOf(" lines ", StringComparison.Ordinal);
        var parsed = linesAt < 0 ? rest.Trim() : rest[..linesAt].Trim();
        return parsed.Replace('\\', '/');
    }

    private static bool IsSuccessfulRead(string result)
    {
        if (string.IsNullOrWhiteSpace(result) || !result.StartsWith("# ", StringComparison.Ordinal))
        {
            return false;
        }

        var headerEnd = result.IndexOf('\n');
        return headerEnd >= 0 && !result.AsSpan(headerEnd + 1).SequenceEqual("(empty range)");
    }

    private static int[] ComputeFairAllocations(List<string> excerpts, int contentBudget)
    {
        var count = excerpts.Count;
        var order = new int[count];
        for (var i = 0; i < count; i++)
        {
            order[i] = i;
        }

        Array.Sort(order, (left, right) => excerpts[left].Length.CompareTo(excerpts[right].Length));

        var allocated = new int[count];
        var remainingBudget = contentBudget;
        var remainingCount = count;
        for (var i = 0; i < count; i++)
        {
            var fairShare = remainingBudget / remainingCount;
            var index = order[i];
            if (excerpts[index].Length <= fairShare)
            {
                allocated[index] = excerpts[index].Length;
                remainingBudget -= excerpts[index].Length;
                remainingCount--;
                continue;
            }

            for (var j = i; j < count; j++)
            {
                allocated[order[j]] = fairShare;
            }

            break;
        }

        return allocated;
    }

    private static string TrimExcerpt(string excerpt, int maxLength)
    {
        if (maxLength <= TruncatedSuffix.Length)
        {
            return excerpt[..SafeCut(excerpt, Math.Max(0, maxLength))];
        }

        var keep = maxLength - TruncatedSuffix.Length;
        var headerEnd = excerpt.IndexOf('\n');
        var cut = excerpt.LastIndexOf('\n', keep);
        if (cut > headerEnd && cut > 0)
        {
            keep = cut;
        }

        return excerpt[..SafeCut(excerpt, keep)] + TruncatedSuffix;
    }

    private static int SafeCut(string excerpt, int keep)
    {
        if (keep > 0 && keep < excerpt.Length && char.IsHighSurrogate(excerpt[keep - 1]))
        {
            return keep - 1;
        }

        return keep;
    }

    private readonly record struct CapturedRead(string Path, string Excerpt);
}
