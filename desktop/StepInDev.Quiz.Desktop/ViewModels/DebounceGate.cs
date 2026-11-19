namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class DebounceGate
{
    private CancellationTokenSource? _cts;

    public async Task RunAsync(Func<CancellationToken, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_cts is not null)
        {
            await _cts.CancelAsync();
            _cts.Dispose();
        }

        var cts = new CancellationTokenSource();
        _cts = cts;
        await action(cts.Token);
    }

    public void CancelPending() => _cts?.Cancel();
}
