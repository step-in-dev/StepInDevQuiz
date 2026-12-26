using System.Windows.Input;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class TypingAttemptsPanelViewModel : IAttemptsPanelHost
{
    public QuizAttemptSelectionController Selection { get; } = new();

    public bool ShowSelectionBar => HasAttempts && Selection.HasSelection;

    private void WireSelectionController()
    {
        Selection.PropertyChanged += (_, _) => OnPropertyChanged(nameof(ShowSelectionBar));
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(HasAttempts))
            {
                OnPropertyChanged(nameof(ShowSelectionBar));
            }
        };
    }

    [RelayCommand]
    private void ClearSelection() => Selection.Clear(Attempts);

    [RelayCommand]
    private void ToggleSelectAll() => Selection.ToggleAll(Attempts);

    internal void ToggleRowSelection(TypingAttemptRowViewModel row, bool isShiftHeld) =>
        Selection.ToggleRow(row, Attempts, isShiftHeld);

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
            await _shell.Services.For<ITypingAttemptService>().UseAsync(service =>
                service.DeleteAttempts(attemptIds, cancellationToken));
            Selection.Forget(attemptIds, Attempts);
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось удалить результаты: {FormatExceptionDetail(ex)}");
    }

    public async Task MoveAttemptsToRunAsync(IReadOnlyList<Guid> attemptIds, Guid targetRunId)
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
            var moved = await _shell.Services.For<ITypingRunService>().UseAsync(service =>
                service.MoveAttempts(distinctIds, targetRunId, cancellationToken));
            Selection.Forget(distinctIds, Attempts);
            await SyncFromEditorAsync(cancellationToken);
            if (!_disposed)
            {
                _shell.Notifier.Show(
                    QuizAttemptsPanelViewModel.FormatMoveToast(singleName, distinctIds.Count, moved, targetLabel),
                    NotificationType.Success);
            }
        }, ex => distinctIds.Count == 1
            ? $"Не удалось перенести результат: {FormatExceptionDetail(ex)}"
            : $"Не удалось перенести результаты: {FormatExceptionDetail(ex)}");
    }

    public async Task MoveAttemptsToNewRunAsync(IReadOnlyList<Guid> attemptIds, string? name)
    {
        var distinctIds = attemptIds.Distinct().ToList();
        if (_disposed || distinctIds.Count == 0)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            var result = await _shell.Services.For<ITypingRunService>().UseAsync(service =>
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

    ICommand IAttemptsPanelHost.SelectRunByIdCommand => SelectRunByIdCommand;

    ICommand IAttemptsPanelHost.SelectActiveRunCommand => SelectActiveRunCommand;

    ICommand IAttemptsPanelHost.StartNewRunCommand => StartNewRunCommand;

    ICommand IAttemptsPanelHost.RenameRunCommand => RenameRunCommand;

    ICommand IAttemptsPanelHost.SetActiveRunCommand => SetActiveRunCommand;

    ICommand IAttemptsPanelHost.DeleteRunCommand => DeleteRunCommand;

    ICommand IAttemptsPanelHost.ClearSelectionCommand => ClearSelectionCommand;

    ICommand IAttemptsPanelHost.DeleteSelectedAttemptsCommand => DeleteSelectedAttemptsCommand;

    private List<IAttemptRowItem> SelectedRows() =>
        Attempts.Where(row => row.IsSelected).Cast<IAttemptRowItem>().ToList();
}
