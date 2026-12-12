using System.Diagnostics;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Multi-selection and batch move/delete for the results table. The heavy
/// state machine lives in <see cref="QuizAttemptSelectionController"/>; this
/// partial only wires it to services, toasts, and view-change clearing.
/// </summary>
public sealed partial class QuizAttemptsPanelViewModel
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
    private void ToggleSelectAll() => Selection.ToggleAll(Attempts, RunsController.Summaries);

    internal void ToggleRowSelection(QuizAttemptRowViewModel row, bool isShiftHeld) =>
        Selection.ToggleRow(row, Attempts, RunsController.Summaries, isShiftHeld);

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

    internal IReadOnlyList<QuizRunMoveTargetViewModel> GetMoveTargetsFor(
        IReadOnlyList<QuizAttemptRowViewModel> rows) =>
        QuizAttemptSelectionController.BuildMoveTargetsFor(rows, RunsController.Summaries);

    [RelayCommand]
    private async Task MoveAttemptAsync(MoveAttemptToRunRequest? request)
    {
        if (request is null || _disposed)
        {
            return;
        }

        try
        {
            await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.MoveAttempt(request.AttemptId, request.TargetRunId, _lifetime.Token));
            RefreshNow();
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _shell.Notifier.Show(
                $"Не удалось перенести результат: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
    }

    [RelayCommand]
    private async Task MoveSelectedToRunAsync(Guid targetRunId) =>
        await MoveAttemptsToRunAsync(Selection.GetSelectedIds(Attempts), targetRunId);

    [RelayCommand]
    private async Task MoveSelectedToNewRunAsync(string? name) =>
        await MoveAttemptsToNewRunAsync(Selection.GetSelectedIds(Attempts), name);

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

        try
        {
            await _shell.Services.For<IQuizAttemptService>().UseAsync(service =>
                service.DeleteAttempts(attemptIds, _lifetime.Token));
            Selection.Forget(attemptIds, Attempts, RunsController.Summaries);
            await SyncFromEditorAsync(_lifetime.Token);
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _shell.Notifier.Show(
                $"Не удалось удалить результаты: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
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
        try
        {
            var moved = await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.MoveAttempts(distinctIds, targetRunId, _lifetime.Token));
            Selection.Forget(distinctIds, Attempts, RunsController.Summaries);
            RefreshNow();
            if (!_disposed)
            {
                _shell.Notifier.Show(
                    FormatMoveToast(singleName, distinctIds.Count, moved, targetLabel),
                    NotificationType.Success);
            }
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _shell.Notifier.Show(
                FormatMoveError(distinctIds.Count, ex),
                NotificationType.Error);
        }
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

        try
        {
            var result = await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.MoveAttemptsToNewRun(distinctIds, name?.Trim(), _lifetime.Token));
            Selection.Forget(distinctIds, Attempts, RunsController.Summaries);
            RunsController.Select(result.NewRun.Id);
            RefreshNow();
            if (!_disposed)
            {
                _shell.Notifier.Show(
                    $"Создана группа «{QuizRunsController.FormatLabel(result.NewRun)}» ({result.MovedCount}).",
                    NotificationType.Success);
            }
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _shell.Notifier.Show(
                $"Не удалось создать группу: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
    }

    private List<QuizAttemptRowViewModel> SelectedRows() =>
        Attempts.Where(row => row.IsSelected).ToList();

    private static string FormatMoveError(int requestedCount, Exception ex) =>
        requestedCount == 1
            ? $"Не удалось перенести результат: {FormatExceptionDetail(ex)}"
            : $"Не удалось перенести результаты: {FormatExceptionDetail(ex)}";

    private static string FormatMoveToast(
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
