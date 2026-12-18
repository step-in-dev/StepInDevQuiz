using System.Text;

namespace StepInDev.Quiz.Application.Llm;

internal sealed class CapturingLlmToolSession : ILlmToolSession
{
    public const int MaxCapturedChars = 10_000;
    public const int MaxRecentReads = 6;

    private const string TruncatedSuffix = "\n… (truncated)";

    private readonly ILlmToolSession _inner;
    private readonly object _gate = new();
    private readonly List<string> _excerpts = [];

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

    public string? FormatCapturedExcerpts()
    {
        List<string> snapshot;
        lock (_gate)
        {
            if (_excerpts.Count == 0)
            {
                return null;
            }

            snapshot = [.. _excerpts];
        }

        var contentBudget = MaxCapturedChars - (snapshot.Count - 1) * 2;
        var totalLength = 0;
        for (var i = 0; i < snapshot.Count; i++)
        {
            totalLength += snapshot[i].Length;
        }

        if (totalLength <= contentBudget)
        {
            return string.Join("\n\n", snapshot);
        }

        var allocated = ComputeFairAllocations(snapshot, contentBudget);
        var builder = new StringBuilder(MaxCapturedChars);
        for (var i = 0; i < snapshot.Count; i++)
        {
            if (i > 0)
            {
                builder.Append("\n\n");
            }

            var excerpt = snapshot[i];
            builder.Append(excerpt.Length <= allocated[i]
                ? excerpt
                : TrimExcerpt(excerpt, allocated[i]));
        }

        return builder.ToString();
    }

    private void RecordExcerpt(string excerpt)
    {
        lock (_gate)
        {
            if (_excerpts.Exists(existing => string.Equals(existing, excerpt, StringComparison.Ordinal)))
            {
                return;
            }

            _excerpts.Add(excerpt);
            if (_excerpts.Count > MaxRecentReads)
            {
                _excerpts.RemoveAt(0);
            }
        }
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
}
