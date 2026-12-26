using System.Windows.Input;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Attempts;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class AttemptsPanelViewModelBase<TEditor, TRow>
{
    private void WireRunsController()
    {
        WireSelectionController();
        RunsController.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(QuizRunsController.TotalAttemptCount))
            {
                NotifyTabHeaderChanged();
            }

            if (args.PropertyName is nameof(QuizRunsController.ShowClearAllAttempts)
                or nameof(QuizRunsController.RunCount)
                or nameof(QuizRunsController.HasRuns))
            {
                OnPropertyChanged(nameof(ShowOverflow));
            }
        };
        RunsController.SelectionChanged += (_, _) =>
        {
            if (_clearingAttempts)
            {
                return;
            }

            Selection.Clear(Attempts);
            NotifyTabHeaderChanged();
            if (Attempts.Count == 0)
            {
                EmptyMessage = EmptyMessageForCurrentSelection();
            }
        };
    }

    private void WireSelectionController() =>
        Selection.PropertyChanged += (_, _) => OnPropertyChanged(nameof(ShowSelectionBar));

    protected string EmptyMessageForCurrentSelection() =>
        AttemptPanelRunStateHelper.EmptyMessageForCurrentSelection(RunsController);

    [RelayCommand]
    private void SelectRunById(Guid? runId)
    {
        if (IsDisposed)
        {
            return;
        }

        RunsController.Select(runId);
        RefreshNow();
    }

    [RelayCommand]
    private void SelectActiveRun()
    {
        if (IsDisposed || RunsController.ActiveRun is not { } active)
        {
            return;
        }

        RunsController.Select(active.Id);
        RefreshNow();
    }

    [RelayCommand]
    private async Task StartNewRunAsync(string? name)
    {
        var ownerId = CurrentOwnerId;
        if (ownerId is null || IsDisposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            var created = await StartNewRunServiceAsync(ownerId.Value, name?.Trim(), cancellationToken);
            if (CurrentOwnerId == ownerId.Value)
            {
                RunsController.Select(created.Id);
            }

            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось создать группу: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand]
    private async Task RenameRunAsync(Guid? runId)
    {
        var run = RunsController.GetRun(runId ?? RunsController.SelectedRunId);
        if (run is null || IsDisposed)
        {
            return;
        }

        var name = await PromptRunNameAsync(
            "Переименовать группу",
            "Название (можно оставить пустым):",
            run.Name,
            "Например, 8А (1 гр.)",
            QuizRun.NameMaxLength,
            true);
        if (name is null || IsDisposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await RenameRunServiceAsync(run.Id, name.Trim(), cancellationToken);
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось переименовать группу: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand]
    private async Task SetActiveRunAsync(Guid? runId)
    {
        var ownerId = CurrentOwnerId;
        var run = RunsController.GetRun(runId ?? RunsController.SelectedRunId);
        if (ownerId is null || run is null || IsDisposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await SetActiveRunServiceAsync(run.Id, cancellationToken);
            if (CurrentOwnerId == ownerId.Value)
            {
                RunsController.Select(run.Id);
            }

            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось сделать группу текущей: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand]
    private async Task DeleteRunAsync(Guid? runId)
    {
        var run = RunsController.GetRun(runId ?? RunsController.SelectedRunId);
        if (run is null || IsDisposed)
        {
            return;
        }

        var confirmed = await ConfirmAsync(
            "Удалить группу",
            $"Удалить группу «{QuizRunsController.FormatLabel(run)}» и все её результаты ({run.AttemptCount})?");
        if (!confirmed || IsDisposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await DeleteRunServiceAsync(run.Id, cancellationToken);
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось удалить группу: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand]
    private void ClearSelection() => Selection.Clear(Attempts);

    [RelayCommand]
    private void ToggleSelectAll() => Selection.ToggleAll(Attempts);

    internal void ToggleRowSelection(TRow row, bool isShiftHeld) =>
        Selection.ToggleRow(row, Attempts, isShiftHeld);

    /// <summary>
    /// File-manager rule: acting on a row inside a multi-selection acts on the
    /// whole selection; acting on an unselected row acts only on that row.
    /// </summary>
    public IReadOnlyList<IAttemptRowItem> ResolveActionRows(IAttemptRowItem? pivot)
    {
        if (pivot is null)
        {
            return SelectedRows();
        }

        return pivot.IsSelected && Selection.SelectedCount > 1
            ? SelectedRows()
            : [pivot];
    }

    public IReadOnlyList<QuizRunOptionViewModel> GetMoveTargetsFor(IReadOnlyList<IAttemptRowItem> rows) =>
        QuizAttemptSelectionController.BuildMoveTargetsFor(rows, RunsController.Summaries);

    [RelayCommand]
    private async Task DeleteSelectedAttemptsAsync()
    {
        var attemptIds = Selection.GetSelectedIds(Attempts);
        if (attemptIds.Count == 0 || IsDisposed)
        {
            return;
        }

        var confirmed = await ConfirmAsync(
            "Удалить результаты",
            $"Удалить выбранные результаты ({attemptIds.Count})?");
        if (!confirmed || IsDisposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await DeleteAttemptsServiceAsync(attemptIds, cancellationToken);
            Selection.Forget(attemptIds, Attempts);
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось удалить результаты: {FormatExceptionDetail(ex)}");
    }

    public async Task MoveAttemptsToRunAsync(IReadOnlyList<Guid> attemptIds, Guid targetRunId)
    {
        var distinctIds = attemptIds.Distinct().ToList();
        if (IsDisposed || distinctIds.Count == 0 || targetRunId == Guid.Empty)
        {
            return;
        }

        var singleName = distinctIds.Count == 1
            ? Attempts.FirstOrDefault(row => row.Id == distinctIds[0])?.FullName
            : null;
        var targetLabel = RunsController.LabelFor(targetRunId);
        await RunWithErrorToastAsync(async cancellationToken =>
        {
            var moved = await MoveAttemptsServiceAsync(distinctIds, targetRunId, cancellationToken);
            Selection.Forget(distinctIds, Attempts);
            await SyncFromEditorAsync(cancellationToken);
            if (!IsDisposed)
            {
                Shell.Notifier.Show(
                    AttemptPanelRunStateHelper.FormatMoveToast(singleName, distinctIds.Count, moved, targetLabel),
                    NotificationType.Success);
            }
        }, ex => AttemptPanelRunStateHelper.FormatMoveError(distinctIds.Count, ex));
    }

    public async Task MoveAttemptsToNewRunAsync(IReadOnlyList<Guid> attemptIds, string? name)
    {
        var ownerId = CurrentOwnerId;
        var distinctIds = attemptIds.Distinct().ToList();
        if (IsDisposed || distinctIds.Count == 0)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            var (newRun, movedCount) = await MoveAttemptsToNewRunServiceAsync(
                distinctIds,
                name?.Trim(),
                cancellationToken);
            if (!IsDisposed && CurrentOwnerId == ownerId)
            {
                RunsController.Select(newRun.Id);
            }

            await SyncFromEditorAsync(cancellationToken);
            if (!IsDisposed)
            {
                Shell.Notifier.Show(
                    $"Создана группа «{QuizRunsController.FormatLabel(newRun)}» ({movedCount}).",
                    NotificationType.Success);
            }
        }, ex => $"Не удалось создать группу: {FormatExceptionDetail(ex)}");
    }

    internal void ApplyRowRunState() =>
        AttemptPanelRunStateHelper.ApplyRowRunState(Attempts, RunsController, Selection);

    private List<IAttemptRowItem> SelectedRows() =>
        Attempts.Where(row => row.IsSelected).Cast<IAttemptRowItem>().ToList();

    private Guid? CurrentOwnerId
    {
        get
        {
            lock (Gate)
            {
                return IsDisposed ? null : OwnerId;
            }
        }
    }

    ICommand IAttemptsPanelHost.SelectRunByIdCommand => SelectRunByIdCommand;

    ICommand IAttemptsPanelHost.SelectActiveRunCommand => SelectActiveRunCommand;

    ICommand IAttemptsPanelHost.StartNewRunCommand => StartNewRunCommand;

    ICommand IAttemptsPanelHost.RenameRunCommand => RenameRunCommand;

    ICommand IAttemptsPanelHost.SetActiveRunCommand => SetActiveRunCommand;

    ICommand IAttemptsPanelHost.DeleteRunCommand => DeleteRunCommand;

    ICommand IAttemptsPanelHost.ClearSelectionCommand => ClearSelectionCommand;

    ICommand IAttemptsPanelHost.DeleteSelectedAttemptsCommand => DeleteSelectedAttemptsCommand;

    protected abstract Task<IAttemptRunSummary> StartNewRunServiceAsync(
        Guid ownerId,
        string? name,
        CancellationToken cancellationToken);

    protected abstract Task RenameRunServiceAsync(
        Guid runId,
        string name,
        CancellationToken cancellationToken);

    protected abstract Task SetActiveRunServiceAsync(
        Guid runId,
        CancellationToken cancellationToken);

    protected abstract Task DeleteRunServiceAsync(
        Guid runId,
        CancellationToken cancellationToken);

    protected abstract Task<int> MoveAttemptsServiceAsync(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId,
        CancellationToken cancellationToken);

    protected abstract Task<(IAttemptRunSummary NewRun, int MovedCount)> MoveAttemptsToNewRunServiceAsync(
        IReadOnlyList<Guid> attemptIds,
        string? name,
        CancellationToken cancellationToken);

    protected abstract Task RenameAttemptServiceAsync(
        Guid attemptId,
        string fullName,
        CancellationToken cancellationToken);

    protected abstract Task DeleteAttemptServiceAsync(
        Guid attemptId,
        CancellationToken cancellationToken);

    protected abstract Task DeleteAttemptsServiceAsync(
        IReadOnlyList<Guid> attemptIds,
        CancellationToken cancellationToken);

    protected abstract Task DeleteAllAttemptsServiceAsync(
        Guid ownerId,
        CancellationToken cancellationToken);
}
