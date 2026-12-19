using System.Runtime.ExceptionServices;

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

    public static Task<TResult[]> RunBoundedAsync<TItem, TResult>(
        IReadOnlyList<TItem> items,
        Func<TItem, int, CancellationToken, Task<TResult>> worker,
        int maxConcurrency,
        CancellationToken cancellationToken) =>
        RunBoundedCoreAsync(items, worker, maxConcurrency, cancelOnFailure: false, cancellationToken);

    public static Task<TResult[]> RunBoundedFailFastAsync<TItem, TResult>(
        IReadOnlyList<TItem> items,
        Func<TItem, int, CancellationToken, Task<TResult>> worker,
        int maxConcurrency,
        CancellationToken cancellationToken) =>
        RunBoundedCoreAsync(items, worker, maxConcurrency, cancelOnFailure: true, cancellationToken);

    private static async Task<TResult[]> RunBoundedCoreAsync<TItem, TResult>(
        IReadOnlyList<TItem> items,
        Func<TItem, int, CancellationToken, Task<TResult>> worker,
        int maxConcurrency,
        bool cancelOnFailure,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(worker);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConcurrency);

        using var run = new BoundedRun<TItem, TResult>(items, worker, maxConcurrency, cancelOnFailure, cancellationToken);
        return await run.ExecuteAsync().ConfigureAwait(false);
    }

    private sealed class BoundedRun<TItem, TResult> : IDisposable
    {
        private readonly IReadOnlyList<TItem> _items;
        private readonly Func<TItem, int, CancellationToken, Task<TResult>> _worker;
        private readonly SemaphoreSlim _gate;
        private readonly CancellationTokenSource? _failureCts;
        private readonly CancellationToken _userCancellation;
        private readonly CancellationToken _token;
        private readonly TResult[] _results;
        private readonly FailureBox _failure = new();

        public BoundedRun(
            IReadOnlyList<TItem> items,
            Func<TItem, int, CancellationToken, Task<TResult>> worker,
            int maxConcurrency,
            bool cancelOnFailure,
            CancellationToken cancellationToken)
        {
            _items = items;
            _worker = worker;
            _gate = new SemaphoreSlim(maxConcurrency, maxConcurrency);
            _userCancellation = cancellationToken;
            _failureCts = cancelOnFailure
                ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
                : null;
            _token = _failureCts?.Token ?? cancellationToken;
            _results = new TResult[items.Count];
        }

        public async Task<TResult[]> ExecuteAsync()
        {
            var tasks = new Task[_items.Count];
            for (var index = 0; index < _items.Count; index++)
            {
                var captured = index;
                tasks[captured] = RunOneAsync(captured);
            }

            try
            {
                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
            catch (Exception) when (_failure.Exception is not null)
            {
                ExceptionDispatchInfo.Capture(_failure.Exception).Throw();
            }

            return _results;
        }

        public void Dispose()
        {
            _gate.Dispose();
            _failureCts?.Dispose();
        }

        private async Task RunOneAsync(int index)
        {
            await _gate.WaitAsync(_token).ConfigureAwait(false);
            try
            {
                _results[index] = await _worker(_items[index], index, _token).ConfigureAwait(false);
            }
            catch (Exception ex) when (_failureCts is not null && !_userCancellation.IsCancellationRequested)
            {
                if (ex is not OperationCanceledException)
                {
                    _failure.Capture(ex);
                    await _failureCts.CancelAsync().ConfigureAwait(false);
                }

                throw;
            }
            finally
            {
                _gate.Release();
            }
        }
    }

    private sealed class FailureBox
    {
        private Exception? _exception;

        public Exception? Exception => _exception;

        public void Capture(Exception exception) =>
            Interlocked.CompareExchange(ref _exception, exception, null);
    }
}
