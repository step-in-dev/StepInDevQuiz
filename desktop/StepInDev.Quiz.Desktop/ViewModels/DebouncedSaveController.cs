using System.Diagnostics;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class DebouncedSaveController
{
    private readonly MainViewModel _shell;
    private readonly Action<string> _notifyError;
    private readonly TimeSpan _debounceDelay;
    private readonly DebounceGate _gate = new();
    private bool _failureNotified;

    public DebouncedSaveController(
        MainViewModel shell,
        Action<string> notifyError,
        TimeSpan debounceDelay)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(notifyError);
        _shell = shell;
        _notifyError = notifyError;
        _debounceDelay = debounceDelay;
    }

    public async Task SaveDebouncedAsync(Func<CancellationToken, Task> persistAsync)
    {
        ArgumentNullException.ThrowIfNull(persistAsync);
        try
        {
            _shell.BeginSaving();
            await _gate.RunAsync(async cancellationToken =>
            {
                await Task.Delay(_shell.SaveDebounceOverride ?? _debounceDelay, cancellationToken);
                await persistAsync(cancellationToken);
                _failureNotified = false;
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            ReportFailure(ex);
        }
    }

    public async Task SaveNowAsync(Func<CancellationToken, Task> persistAsync)
    {
        ArgumentNullException.ThrowIfNull(persistAsync);
        try
        {
            _shell.BeginSaving();
            await _gate.RunAsync(async cancellationToken =>
            {
                await persistAsync(cancellationToken);
                _failureNotified = false;
            });
        }
        catch (OperationCanceledException ex)
        {
            Debug.WriteLine(ex);
        }
        catch (Exception ex)
        {
            ReportFailure(ex);
            throw new QuizSaveException(ex);
        }
    }

    public void CancelPending() => _gate.CancelPending();

    private void ReportFailure(Exception ex)
    {
        _shell.MarkSaveFailed(ex);
        if (_failureNotified)
        {
            return;
        }

        _failureNotified = true;
        _notifyError(ExceptionText.Format(ex));
    }
}
