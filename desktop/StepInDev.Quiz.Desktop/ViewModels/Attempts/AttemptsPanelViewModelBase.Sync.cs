using StepInDev.Quiz.Application.Attempts;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class AttemptsPanelViewModelBase<TEditor, TRow>
{
    private Task PollLoopAsync(CancellationToken cancellationToken) =>
        AttemptPanelRunStateHelper.RunPollLoopAsync(SyncFromEditorAsync, cancellationToken);

    protected bool IsStale(int generation) =>
        generation != _syncGeneration || LifetimeToken.IsCancellationRequested;

    private async Task SyncFromEditorAsync(CancellationToken cancellationToken)
    {
        var generation = Interlocked.Increment(ref _syncGeneration);
        var editor = SelectedEditor();
        var ownerId = ResolveOwnerId(editor);
        if (ownerId is null || editor is null)
        {
            lock (Gate)
            {
                if (IsStale(generation))
                {
                    return;
                }

                if (OwnerId is not null || TrackingEnabled || HasLoadedTracking)
                {
                    OwnerId = null;
                    TrackingEnabled = false;
                    HasLoadedTracking = false;
                    ShowResultsChrome = false;
                    ClearAttemptsUnlocked(_emptyOwnerMessage);
                    OnOwnerClearedUnlocked();
                }
                else
                {
                    EmptyMessage = _emptyOwnerMessage;
                }
            }

            return;
        }

        var tracking = await TryLoadTrackingEnabledAsync(editor, ownerId.Value, generation, cancellationToken);
        if (tracking is null)
        {
            return;
        }

        Guid? activeOwnerId;
        lock (Gate)
        {
            activeOwnerId = ApplyTrackingStateUnlocked(ownerId.Value, tracking.Value, generation);
        }

        if (activeOwnerId is null)
        {
            return;
        }

        await RefreshAttemptSummariesAsync(activeOwnerId.Value, generation, cancellationToken);
    }

    private async Task<bool?> TryLoadTrackingEnabledAsync(
        TEditor editor,
        Guid ownerId,
        int generation,
        CancellationToken cancellationToken)
    {
        try
        {
            var trackingEnabled = await LoadTrackingEnabledAsync(editor, cancellationToken);
            return IsStale(generation) ? null : trackingEnabled;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            lock (Gate)
            {
                if (IsStale(generation))
                {
                    return null;
                }

                if (OwnerId != ownerId || !HasLoadedTracking)
                {
                    // Don't keep showing another owner's rows while settings are unknown.
                    OwnerId = ownerId;
                    TrackingEnabled = false;
                    HasLoadedTracking = false;
                    ShowResultsChrome = false;
                    ClearAttemptsUnlocked(FormatLoadError(ex));
                    OnTrackingLoadFailedUnlocked();
                    return null;
                }

                return TrackingEnabled;
            }
        }
    }

    private Guid? ApplyTrackingStateUnlocked(Guid ownerId, bool trackingEnabled, int generation)
    {
        if (IsStale(generation))
        {
            return null;
        }

        var ownerChanged = ownerId != OwnerId;
        var trackingChanged = trackingEnabled != TrackingEnabled;
        var firstLoad = !HasLoadedTracking;
        OwnerId = ownerId;
        TrackingEnabled = trackingEnabled;
        HasLoadedTracking = true;
        ShowResultsChrome = trackingEnabled;

        if (!trackingEnabled)
        {
            var trackingStateChanged = ownerChanged || trackingChanged || firstLoad;
            var needsEmptyMessage = EmptyMessage != AttemptPanelRunStateHelper.CollectionDisabledEmptyMessage;
            if (trackingStateChanged || HasAttempts || needsEmptyMessage)
            {
                ClearAttemptsUnlocked(AttemptPanelRunStateHelper.CollectionDisabledEmptyMessage);
                OnTrackingDisabledUnlocked();
            }

            return null;
        }

        if (ownerChanged || trackingChanged)
        {
            // Drop previous owner rows immediately so a failed refresh cannot leave them visible.
            if (ownerChanged)
            {
                ClearAttemptsUnlocked("Пока нет попыток.");
            }
            else
            {
                EmptyMessage = "Пока нет попыток.";
            }
        }

        return ownerId;
    }

    private async Task RefreshAttemptSummariesAsync(
        Guid activeOwnerId,
        int generation,
        CancellationToken cancellationToken)
    {
        try
        {
            var overview = await LoadRunsOverviewAsync(activeOwnerId, cancellationToken);
            lock (Gate)
            {
                if (IsStale(generation) || OwnerId != activeOwnerId)
                {
                    return;
                }

                RunsController.ApplyOverview(activeOwnerId, overview.Runs);
            }

            await LoadAndSyncSummariesAsync(activeOwnerId, generation, cancellationToken);
            lock (Gate)
            {
                if (IsStale(generation) || OwnerId != activeOwnerId)
                {
                    return;
                }
            }

            SyncOwnerLastAttemptAt(activeOwnerId, overview.LastAttemptAt);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            lock (Gate)
            {
                if (!IsStale(generation) && !HasAttempts)
                {
                    EmptyMessage = FormatLoadError(ex);
                }
            }
        }
    }

    protected sealed record AttemptRowAdapter<TSummary>(
        Func<TSummary, Guid> GetId,
        Func<TSummary, Guid> GetRunId,
        Func<TSummary, DateTimeOffset> GetOpenedAt,
        Func<TRow, TSummary, bool> TryReuseRow,
        Func<TSummary, TRow> CreateRow,
        Action<IReadOnlyList<TSummary>>? BeforeApplyDiff = null);

    protected void SyncAttempts<TSummary>(
        IReadOnlyList<TSummary> summaries,
        int generation,
        Guid expectedOwnerId,
        AttemptRowAdapter<TSummary> adapter)
    {
        lock (Gate)
        {
            if (IsStale(generation) || OwnerId != expectedOwnerId)
            {
                return;
            }

            var ordered = AttemptPanelRunStateHelper.OrderByRunDisplayOrder(
                summaries,
                RunsController,
                adapter.GetRunId,
                adapter.GetOpenedAt);
            var next = AttemptRowListReconciler.BuildNextRows(
                Attempts,
                ordered,
                row => row.Id,
                adapter.GetId,
                adapter.TryReuseRow,
                adapter.CreateRow);
            AttemptSyncCount++;
            adapter.BeforeApplyDiff?.Invoke(ordered);

            if (AttemptRowListReconciler.ApplyDiff(Attempts, next))
            {
                HasAttempts = Attempts.Count > 0;
                NotifyTabHeaderChanged();
            }

            if (!HasAttempts)
            {
                EmptyMessage = EmptyMessageForCurrentSelection();
            }

            ApplyRowRunState();
            OnAfterSyncUnlocked();
        }
    }

    protected abstract Guid? ResolveOwnerId(TEditor? editor);

    protected abstract Task<bool> LoadTrackingEnabledAsync(
        TEditor editor,
        CancellationToken cancellationToken);

    protected abstract Task<(IReadOnlyList<IAttemptRunSummary> Runs, DateTimeOffset? LastAttemptAt)>
        LoadRunsOverviewAsync(Guid ownerId, CancellationToken cancellationToken);

    protected abstract Task LoadAndSyncSummariesAsync(
        Guid ownerId,
        int generation,
        CancellationToken cancellationToken);

    protected abstract void SyncOwnerLastAttemptAt(Guid ownerId, DateTimeOffset? lastAttemptAt);

    protected virtual void OnOwnerClearedUnlocked()
    {
    }

    protected virtual void OnTrackingLoadFailedUnlocked()
    {
    }

    protected virtual void OnTrackingDisabledUnlocked()
    {
    }

    protected virtual void OnAfterSyncUnlocked()
    {
    }
}
