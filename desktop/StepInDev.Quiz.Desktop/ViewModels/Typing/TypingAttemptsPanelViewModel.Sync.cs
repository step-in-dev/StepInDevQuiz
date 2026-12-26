using StepInDev.Quiz.Application.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class TypingAttemptsPanelViewModel
{
    private async Task SyncFromEditorAsync(CancellationToken cancellationToken)
    {
        var generation = Interlocked.Increment(ref _syncGeneration);
        var editor = _selectedEditor();
        var textId = editor is { IsCustom: true } custom ? custom.Id : (Guid?)null;
        if (textId is null || editor is null)
        {
            lock (_gate)
            {
                if (IsStale(generation))
                {
                    return;
                }

                _textId = null;
                _trackingEnabled = false;
                _hasLoadedTracking = false;
                ShowResultsChrome = false;
                ClearAttemptsUnlocked("Выберите текст.");
            }

            return;
        }

        var tracking = await TryLoadTrackingEnabledAsync(editor, textId.Value, generation, cancellationToken);
        if (tracking is null)
        {
            return;
        }

        Guid? activeTextId;
        lock (_gate)
        {
            activeTextId = ApplyTrackingStateUnlocked(textId.Value, tracking.Value, generation);
        }

        if (activeTextId is null)
        {
            return;
        }

        await RefreshAttemptSummariesAsync(activeTextId.Value, generation, cancellationToken);
    }

    private async Task<bool?> TryLoadTrackingEnabledAsync(
        TypingTextEditorViewModel editor,
        Guid textId,
        int generation,
        CancellationToken cancellationToken)
    {
        try
        {
            var taking = await _shell.Services.For<ITypingAttemptService>().UseAsync(service =>
                service.GetTakingSettings(editor.Code, cancellationToken));
            return IsStale(generation) ? null : !taking.Practice;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                if (IsStale(generation))
                {
                    return null;
                }

                if (_textId != textId || !_hasLoadedTracking)
                {
                    _textId = textId;
                    _trackingEnabled = false;
                    _hasLoadedTracking = false;
                    ClearAttemptsUnlocked(FormatLoadError(ex));
                    ShowResultsChrome = false;
                    return null;
                }

                return _trackingEnabled;
            }
        }
    }

    private Guid? ApplyTrackingStateUnlocked(Guid textId, bool trackingEnabled, int generation)
    {
        if (IsStale(generation))
        {
            return null;
        }

        var textChanged = textId != _textId;
        var trackingChanged = trackingEnabled != _trackingEnabled;
        _textId = textId;
        _trackingEnabled = trackingEnabled;
        _hasLoadedTracking = true;
        ShowResultsChrome = trackingEnabled;

        if (!trackingEnabled)
        {
            if (textChanged
                || trackingChanged
                || HasAttempts
                || EmptyMessage != AttemptPanelRunStateHelper.CollectionDisabledEmptyMessage)
            {
                ClearAttemptsUnlocked(AttemptPanelRunStateHelper.CollectionDisabledEmptyMessage);
            }

            return null;
        }

        if (textChanged || trackingChanged)
        {
            if (textChanged)
            {
                ClearAttemptsUnlocked("Пока нет попыток.");
            }
            else
            {
                EmptyMessage = "Пока нет попыток.";
            }
        }

        return textId;
    }

    private async Task RefreshAttemptSummariesAsync(
        Guid activeTextId,
        int generation,
        CancellationToken cancellationToken)
    {
        try
        {
            var overview = await _shell.Services.For<ITypingRunService>().UseAsync(service =>
                service.ListByTextId(activeTextId, cancellationToken));
            lock (_gate)
            {
                if (IsStale(generation) || _textId != activeTextId)
                {
                    return;
                }

                RunsController.ApplyOverview(activeTextId, overview.Runs);
            }

            var summaries = await _shell.Services.For<ITypingAttemptService>().UseAsync(service =>
                service.ListByTextId(activeTextId, RunsController.EffectiveRunId, cancellationToken));
            SyncAttempts(summaries, generation, activeTextId);
            lock (_gate)
            {
                if (IsStale(generation) || _textId != activeTextId)
                {
                    return;
                }
            }

            _shell.TypingWorkspace.SyncTextLastAttemptAt(activeTextId, overview.TextLastAttemptAt);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                if (!IsStale(generation) && !HasAttempts)
                {
                    EmptyMessage = FormatLoadError(ex);
                }
            }
        }
    }
}
