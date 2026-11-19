using System.Diagnostics;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class DebounceGate
{
    private CancellationTokenSource? _cts;
    private Task _running = Task.CompletedTask;

    public async Task RunAsync(Func<CancellationToken, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        var previousCts = _cts;
        if (previousCts is not null)
        {
            await previousCts.CancelAsync();
        }

        var previous = _running;
        var cts = new CancellationTokenSource();
        _cts = cts;
        var run = RunCoreAsync(previous, previousCts, action, cts.Token);
        _running = ObserveAsync(run);
        await run;
    }

    public void CancelPending() => _cts?.Cancel();

    private static async Task RunCoreAsync(
        Task previous,
        CancellationTokenSource? previousCts,
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken)
    {
        try
        {
            await previous.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Already observed by the previous RunAsync caller.
            Debug.WriteLine(ex);
        }
        finally
        {
            previousCts?.Dispose();
        }

        cancellationToken.ThrowIfCancellationRequested();
        await action(cancellationToken).ConfigureAwait(false);
    }

    private static async Task ObserveAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Observed by RunAsync's caller.
            Debug.WriteLine(ex);
        }
    }
}
