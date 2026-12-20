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
        var previous = _running;
        var cts = new CancellationTokenSource();
        _cts = cts;

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _running = ObserveAsync(completion.Task);
        _ = RunCoreAsync(completion, previous, previousCts, action, cts.Token);
        await completion.Task;
    }

    public void CancelPending() => _cts?.Cancel();

    private static async Task RunCoreAsync(
        TaskCompletionSource completion,
        Task previous,
        CancellationTokenSource? previousCts,
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken)
    {
        try
        {
            await CancelPreviousAsync(previousCts);

            try
            {
                await previous;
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
            await action(cancellationToken);
            completion.TrySetResult();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            completion.TrySetCanceled(cancellationToken);
        }
        catch (Exception ex)
        {
            completion.TrySetException(ex);
        }
    }

    private static async Task CancelPreviousAsync(CancellationTokenSource? previousCts)
    {
        if (previousCts is null)
        {
            return;
        }

        try
        {
            await previousCts.CancelAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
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
