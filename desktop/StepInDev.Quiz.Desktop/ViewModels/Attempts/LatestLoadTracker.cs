namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class LatestLoadTracker : IDisposable
{
    private readonly CancellationToken _lifetimeToken;
    private readonly object _gate = new();
    private CancellationTokenSource? _activeCts;
    private int _sequence;
    private int _disposed;

    public LatestLoadTracker(CancellationToken lifetimeToken)
    {
        _lifetimeToken = lifetimeToken;
    }

    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    public bool TryBegin(out CancellationTokenSource loadCts, out int sequence)
    {
        CancellationTokenSource? previous;
        lock (_gate)
        {
            if (IsDisposed)
            {
                loadCts = null!;
                sequence = 0;
                return false;
            }

            previous = _activeCts;
            loadCts = CancellationTokenSource.CreateLinkedTokenSource(_lifetimeToken);
            _activeCts = loadCts;
            sequence = ++_sequence;
        }

        CancelSafely(previous);
        return true;
    }

    public bool IsCurrent(int sequence, CancellationTokenSource loadCts) =>
        !IsDisposed
        && Volatile.Read(ref _sequence) == sequence
        && !loadCts.IsCancellationRequested;

    public bool End(CancellationTokenSource loadCts, bool keepLoadingOnCancel)
    {
        var clearLoading = false;
        lock (_gate)
        {
            if (ReferenceEquals(_activeCts, loadCts))
            {
                _activeCts = null;
                clearLoading = !keepLoadingOnCancel;
            }
        }

        loadCts.Dispose();
        return clearLoading;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        CancellationTokenSource? active;
        lock (_gate)
        {
            active = _activeCts;
        }

        CancelSafely(active);
    }

    private static void CancelSafely(CancellationTokenSource? cts)
    {
        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed in the owner's End() call.
        }
    }
}
