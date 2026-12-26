using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class TypingAttemptsPanelViewModel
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
            Selection.Clear(Attempts);
            NotifyTabHeaderChanged();
            if (Attempts.Count == 0)
            {
                EmptyMessage = EmptyMessageForCurrentSelection();
            }
        };
    }

    private string EmptyMessageForCurrentSelection() =>
        AttemptPanelRunStateHelper.EmptyMessageForCurrentSelection(RunsController);

    [RelayCommand]
    private void SelectRunById(Guid? runId)
    {
        if (_disposed)
        {
            return;
        }

        RunsController.Select(runId);
        RefreshNow();
    }

    [RelayCommand]
    private void SelectActiveRun()
    {
        if (_disposed || RunsController.ActiveRun is not { } active)
        {
            return;
        }

        RunsController.Select(active.Id);
        RefreshNow();
    }

    [RelayCommand]
    private async Task StartNewRunAsync(string? name)
    {
        var textId = CurrentTextId;
        if (textId is null || _disposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            var created = await _shell.Services.For<ITypingRunService>().UseAsync(service =>
                service.StartNewRun(textId.Value, name?.Trim(), cancellationToken));
            RunsController.Select(created.Id);
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось создать группу: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand]
    private async Task RenameRunAsync(Guid? runId)
    {
        var run = RunsController.GetRun(runId ?? RunsController.SelectedRunId);
        if (run is null || _disposed)
        {
            return;
        }

        var name = await PromptRunNameAsync(
            "Переименовать группу",
            "Название (можно оставить пустым):",
            run.Name,
            "Например, 8А (1 гр.)",
            TypingRun.NameMaxLength,
            true);
        if (name is null || _disposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await _shell.Services.For<ITypingRunService>().UseAsync(service =>
                service.RenameRun(run.Id, name.Trim(), cancellationToken));
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось переименовать группу: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand]
    private async Task SetActiveRunAsync(Guid? runId)
    {
        var run = RunsController.GetRun(runId ?? RunsController.SelectedRunId);
        if (run is null || _disposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await _shell.Services.For<ITypingRunService>().UseAsync(service =>
                service.SetActiveRun(run.Id, cancellationToken));
            RunsController.Select(run.Id);
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось сделать группу текущей: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand]
    private async Task DeleteRunAsync(Guid? runId)
    {
        var run = RunsController.GetRun(runId ?? RunsController.SelectedRunId);
        if (run is null || _disposed)
        {
            return;
        }

        var confirmed = await ConfirmAsync(
            "Удалить группу",
            $"Удалить группу «{QuizRunsController.FormatLabel(run)}» и все её результаты ({run.AttemptCount})?");
        if (!confirmed || _disposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await _shell.Services.For<ITypingRunService>().UseAsync(service =>
                service.DeleteRun(run.Id, cancellationToken));
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось удалить группу: {FormatExceptionDetail(ex)}");
    }

    private List<TypingAttemptSummary> OrderSummariesForDisplay(
        IReadOnlyList<TypingAttemptSummary> summaries) =>
        AttemptPanelRunStateHelper.OrderByRunDisplayOrder(
            summaries, RunsController, item => item.RunId, item => item.OpenedAt);

    private void ApplyRowRunState() =>
        AttemptPanelRunStateHelper.ApplyRowRunState(Attempts, RunsController, Selection);

    private Guid? CurrentTextId
    {
        get
        {
            lock (_gate)
            {
                return _disposed ? null : _textId;
            }
        }
    }
}
