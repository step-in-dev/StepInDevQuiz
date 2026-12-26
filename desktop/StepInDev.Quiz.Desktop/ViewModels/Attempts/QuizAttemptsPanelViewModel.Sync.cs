using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptsPanelViewModel
{
    private async Task SyncFromEditorAsync(CancellationToken cancellationToken)
    {
        var generation = Interlocked.Increment(ref _syncGeneration);

        var editor = _selectedEditor();
        var quizId = editor?.Id;
        if (quizId is null || editor is null)
        {
            lock (_gate)
            {
                if (IsStale(generation))
                {
                    return;
                }

                if (_quizId is not null || _trackingEnabled)
                {
                    _quizId = null;
                    _trackingEnabled = false;
                    ClearAttemptsUnlocked("Выберите тест.");
                    ResetErrorAnalysisUnlocked();
                }
                else
                {
                    EmptyMessage = "Выберите тест.";
                }
            }

            return;
        }

        var tracking = await TryLoadTrackingEnabledAsync(editor, quizId.Value, generation, cancellationToken);
        if (tracking is null)
        {
            return;
        }

        Guid? activeQuizId;
        lock (_gate)
        {
            activeQuizId = ApplyTrackingStateUnlocked(quizId.Value, tracking.Value, generation);
        }

        if (activeQuizId is null)
        {
            return;
        }

        await RefreshAttemptSummariesAsync(activeQuizId.Value, generation, cancellationToken);
    }

    private async Task<bool?> TryLoadTrackingEnabledAsync(
        QuizEditorViewModel editor,
        Guid quizId,
        int generation,
        CancellationToken cancellationToken)
    {
        try
        {
            // Match student host/API: persisted quiz mode, not the unsaved editor draft.
            var taking = await _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
                service.GetTakingSettings(editor.Code, cancellationToken));
            if (IsStale(generation))
            {
                return null;
            }

            return !taking.Practice;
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

                if (_quizId != quizId || !_hasLoadedTracking)
                {
                    // Don't keep showing another quiz's rows while settings are unknown.
                    _quizId = quizId;
                    _trackingEnabled = false;
                    _hasLoadedTracking = false;
                    ClearAttemptsUnlocked(FormatLoadError(ex));
                    ResetErrorAnalysisUnlocked(pendingLoad: true);
                    return null;
                }

                return _trackingEnabled;
            }
        }
    }

    private Guid? ApplyTrackingStateUnlocked(Guid quizId, bool trackingEnabled, int generation)
    {
        if (IsStale(generation))
        {
            return null;
        }

        var quizChanged = quizId != _quizId;
        var trackingChanged = trackingEnabled != _trackingEnabled;
        _quizId = quizId;
        _trackingEnabled = trackingEnabled;
        _hasLoadedTracking = true;
        ShowResultsChrome = trackingEnabled;

        if (!trackingEnabled)
        {
            if (quizChanged
                || trackingChanged
                || HasAttempts
                || EmptyMessage != CollectionDisabledEmptyMessage)
            {
                ClearAttemptsUnlocked(CollectionDisabledEmptyMessage);
                ResetErrorAnalysisUnlocked();
            }

            return null;
        }

        if (quizChanged || trackingChanged)
        {
            // Drop previous quiz rows immediately so a failed refresh cannot leave them visible.
            if (quizChanged)
            {
                ClearAttemptsUnlocked("Пока нет попыток.");
            }
            else
            {
                EmptyMessage = "Пока нет попыток.";
            }
        }

        return quizId;
    }

    private async Task RefreshAttemptSummariesAsync(
        Guid activeQuizId,
        int generation,
        CancellationToken cancellationToken)
    {
        try
        {
            var overview = await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.ListByQuizId(activeQuizId, cancellationToken));
            lock (_gate)
            {
                if (IsStale(generation) || _quizId != activeQuizId)
                {
                    return;
                }

                RunsController.ApplyOverview(activeQuizId, overview);
            }

            var summaries = await _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
                service.ListByQuizId(activeQuizId, RunsController.EffectiveRunId, cancellationToken));
            SyncAttempts(summaries, generation, activeQuizId);
            lock (_gate)
            {
                if (IsStale(generation) || _quizId != activeQuizId)
                {
                    return;
                }
            }

            _shell.QuizWorkspace.SyncQuizLastAttemptAt(activeQuizId, overview.QuizLastAttemptAt);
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
                    return;
                }

                // Keep the last successful list for this quiz if the DB is briefly locked.
                if (!HasAttempts)
                {
                    EmptyMessage = FormatLoadError(ex);
                }
            }
        }
    }
}
