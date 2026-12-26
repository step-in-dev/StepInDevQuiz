using System.Windows.Input;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Multi-selection and batch move/delete for the results table. The heavy
/// state machine lives in <see cref="QuizAttemptSelectionController"/>; this
/// partial only wires it to services, toasts, and view-change clearing.
/// </summary>
public sealed partial class QuizAttemptsPanelViewModel : IAttemptsPanelHost
{
    public QuizAttemptSelectionController Selection { get; } = new();

    public bool ShowSelectionBar => ShowStudentsList && Selection.HasSelection;

    internal void WireSelectionController()
    {
        Selection.PropertyChanged += (_, _) => OnPropertyChanged(nameof(ShowSelectionBar));
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is not (nameof(HasAttempts) or nameof(ShowErrorAnalysis)))
            {
                return;
            }

            if (ShowErrorAnalysis)
            {
                Selection.Clear(Attempts);
            }

            OnPropertyChanged(nameof(ShowSelectionBar));
        };
    }

    [RelayCommand]
    private void ClearSelection() => Selection.Clear(Attempts);

    [RelayCommand]
    private void ToggleSelectAll() => Selection.ToggleAll(Attempts);

    internal void ToggleRowSelection(QuizAttemptRowViewModel row, bool isShiftHeld) =>
        Selection.ToggleRow(row, Attempts, isShiftHeld);

    /// <summary>
    /// File-manager rule: acting on a row inside a multi-selection acts on the
    /// whole selection; acting on an unselected row acts only on that row.
    /// </summary>
    internal IReadOnlyList<QuizAttemptRowViewModel> ResolveActionRows(QuizAttemptRowViewModel? pivot)
    {
        if (pivot is null)
        {
            return SelectedRows();
        }

        return pivot.IsSelected && Selection.SelectedCount > 1
            ? SelectedRows()
            : [pivot];
    }

    internal IReadOnlyList<QuizRunOptionViewModel> GetMoveTargetsFor(
        IReadOnlyList<QuizAttemptRowViewModel> rows) =>
        QuizAttemptSelectionController.BuildMoveTargetsFor(rows, RunsController.Summaries);

    ICommand IAttemptsPanelHost.SelectRunByIdCommand => SelectRunByIdCommand;

    ICommand IAttemptsPanelHost.SelectActiveRunCommand => SelectActiveRunCommand;

    ICommand IAttemptsPanelHost.StartNewRunCommand => StartNewRunCommand;

    ICommand IAttemptsPanelHost.RenameRunCommand => RenameRunCommand;

    ICommand IAttemptsPanelHost.SetActiveRunCommand => SetActiveRunCommand;

    ICommand IAttemptsPanelHost.DeleteRunCommand => DeleteRunCommand;

    ICommand IAttemptsPanelHost.ClearSelectionCommand => ClearSelectionCommand;

    ICommand IAttemptsPanelHost.DeleteSelectedAttemptsCommand => DeleteSelectedAttemptsCommand;

    IReadOnlyList<IAttemptRowItem> IAttemptsPanelHost.ResolveActionRows(IAttemptRowItem? pivot) =>
        ResolveActionRows(pivot as QuizAttemptRowViewModel);

    IReadOnlyList<QuizRunOptionViewModel> IAttemptsPanelHost.GetMoveTargetsFor(
        IReadOnlyList<IAttemptRowItem> rows) =>
        QuizAttemptSelectionController.BuildMoveTargetsFor(rows, RunsController.Summaries);

    Task IAttemptsPanelHost.MoveAttemptsToRunAsync(IReadOnlyList<Guid> attemptIds, Guid targetRunId) =>
        MoveAttemptsToRunAsync(attemptIds, targetRunId);

    Task IAttemptsPanelHost.MoveAttemptsToNewRunAsync(IReadOnlyList<Guid> attemptIds, string? name) =>
        MoveAttemptsToNewRunAsync(attemptIds, name);

    [RelayCommand]
    private async Task DeleteSelectedAttemptsAsync()
    {
        var attemptIds = Selection.GetSelectedIds(Attempts);
        if (attemptIds.Count == 0 || _disposed)
        {
            return;
        }

        var confirmed = await ConfirmAsync(
            "Удалить результаты",
            $"Удалить выбранные результаты ({attemptIds.Count})?");
        if (!confirmed || _disposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
                service.DeleteAttempts(attemptIds, cancellationToken));
            Selection.Forget(attemptIds, Attempts);
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось удалить результаты: {FormatExceptionDetail(ex)}");
    }

    internal async Task MoveAttemptsToRunAsync(
        IReadOnlyList<Guid> attemptIds,
        Guid targetRunId)
    {
        var distinctIds = attemptIds.Distinct().ToList();
        if (_disposed || distinctIds.Count == 0 || targetRunId == Guid.Empty)
        {
            return;
        }

        var singleName = distinctIds.Count == 1
            ? Attempts.FirstOrDefault(row => row.Id == distinctIds[0])?.FullName
            : null;
        var targetLabel = RunsController.LabelFor(targetRunId);
        await RunWithErrorToastAsync(async cancellationToken =>
        {
            var moved = await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.MoveAttempts(distinctIds, targetRunId, cancellationToken));
            Selection.Forget(distinctIds, Attempts);
            await SyncFromEditorAsync(cancellationToken);
            if (!_disposed)
            {
                _shell.Notifier.Show(
                    FormatMoveToast(singleName, distinctIds.Count, moved, targetLabel),
                    NotificationType.Success);
            }
        }, ex => FormatMoveError(distinctIds.Count, ex));
    }

    internal async Task MoveAttemptsToNewRunAsync(
        IReadOnlyList<Guid> attemptIds,
        string? name)
    {
        var distinctIds = attemptIds.Distinct().ToList();
        if (_disposed || distinctIds.Count == 0)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            var result = await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.MoveAttemptsToNewRun(distinctIds, name?.Trim(), cancellationToken));
            RunsController.Select(result.NewRun.Id);
            await SyncFromEditorAsync(cancellationToken);
            if (!_disposed)
            {
                _shell.Notifier.Show(
                    $"Создана группа «{QuizRunsController.FormatLabel(result.NewRun)}» ({result.MovedCount}).",
                    NotificationType.Success);
            }
        }, ex => $"Не удалось создать группу: {FormatExceptionDetail(ex)}");
    }

    private List<QuizAttemptRowViewModel> SelectedRows() =>
        Attempts.Where(row => row.IsSelected).ToList();

    private static string FormatMoveError(int requestedCount, Exception ex) =>
        requestedCount == 1
            ? $"Не удалось перенести результат: {FormatExceptionDetail(ex)}"
            : $"Не удалось перенести результаты: {FormatExceptionDetail(ex)}";

    internal static string FormatMoveToast(
        string? singleName,
        int requestedCount,
        int moved,
        string targetLabel)
    {
        if (moved == 0)
        {
            return requestedCount == 1
                ? $"Результат уже в группе «{targetLabel}»."
                : $"Результаты уже в группе «{targetLabel}».";
        }

        if (requestedCount == 1 && !string.IsNullOrWhiteSpace(singleName))
        {
            return $"Результат «{singleName}» перенесён в группу «{targetLabel}».";
        }

        return $"Перенесено результатов: {moved} → «{targetLabel}».";
    }
}
