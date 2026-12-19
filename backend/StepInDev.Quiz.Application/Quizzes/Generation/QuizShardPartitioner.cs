namespace StepInDev.Quiz.Application.Quizzes;

internal static class QuizShardPartitioner
{
    public const int DraftShardThreshold = 8;
    public const int AuditShardThreshold = 6;
    public const int MaxConcurrency = 5;

    public static IReadOnlyList<(int StartIndex, int Count)> Partition(int totalCount, int targetChunkSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(totalCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetChunkSize);

        var chunkCount = Math.Min(totalCount, (totalCount + targetChunkSize - 1) / targetChunkSize);
        var baseSize = totalCount / chunkCount;
        var remainder = totalCount % chunkCount;
        var ranges = new (int StartIndex, int Count)[chunkCount];
        var start = 0;
        for (var index = 0; index < chunkCount; index++)
        {
            var count = baseSize + (index < remainder ? 1 : 0);
            ranges[index] = (start, count);
            start += count;
        }

        return ranges;
    }

    public static int DraftChunkSize(int questionCount) => questionCount > 20 ? 5 : 4;

    public static async Task<TResult[]> RunBoundedAsync<TItem, TResult>(
        IReadOnlyList<TItem> items,
        Func<TItem, int, CancellationToken, Task<TResult>> worker,
        int maxConcurrency,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(worker);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConcurrency);

        var results = new TResult[items.Count];
        using var gate = new SemaphoreSlim(maxConcurrency, maxConcurrency);
        var tasks = new Task[items.Count];
        for (var index = 0; index < items.Count; index++)
        {
            var captured = index;
            tasks[captured] = RunOneAsync(items, worker, results, gate, captured, cancellationToken);
        }

        await Task.WhenAll(tasks).ConfigureAwait(false);
        return results;
    }

    private static async Task RunOneAsync<TItem, TResult>(
        IReadOnlyList<TItem> items,
        Func<TItem, int, CancellationToken, Task<TResult>> worker,
        TResult[] results,
        SemaphoreSlim gate,
        int index,
        CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            results[index] = await worker(items[index], index, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }
}
