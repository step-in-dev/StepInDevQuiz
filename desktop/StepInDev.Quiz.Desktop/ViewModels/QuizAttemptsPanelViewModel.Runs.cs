using System.Diagnostics;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.Input;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed partial class QuizAttemptsPanelViewModel
{
    /// <summary>
    /// Test seam for run-name prompt dialogs (defaults to <see cref="ShellDialogs.PromptTextAsync"/>).
    /// </summary>
    internal Func<string, string, string, string, int, bool, Task<string?>> PromptRunNameAsync { get; set; } =
        (title, message, initial, placeholder, maxLength, allowEmpty) =>
            ShellDialogs.PromptTextAsync(title, message, initial, placeholder, maxLength, allowEmpty);

    private int TotalResultsCount => Math.Max(RunsController.TotalAttemptCount, Attempts.Count);

    public bool ShowOverflow => HasAttempts && RunsController.ShowClearAllAttempts;

    internal void WireRunsController()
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

    internal async Task RunWithErrorToastAsync(
        Func<CancellationToken, Task> action,
        Func<Exception, string> formatError)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await action(_lifetime.Token);
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            if (!_disposed)
            {
                _shell.Notifier.Show(formatError(ex), NotificationType.Error);
            }
        }
    }

    partial void OnHasAttemptsChanged(bool value) => OnPropertyChanged(nameof(ShowOverflow));

    internal string EmptyMessageForCurrentSelection()
    {
        if (RunsController.SelectedRun is { IsActive: true } run
            && !string.IsNullOrWhiteSpace(run.Name))
        {
            return $"В группе «{run.Name.Trim()}» пока нет попыток. Новые попытки учеников появятся здесь.";
        }

        return "Пока нет попыток.";
    }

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
        var quizId = CurrentQuizId;
        if (quizId is null || _disposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            var created = await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.StartNewRun(quizId.Value, name?.Trim(), cancellationToken));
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
            QuizRun.NameMaxLength,
            true);
        if (name is null || _disposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            await _shell.Services.For<IQuizRunService>().UseAsync(service =>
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
            await _shell.Services.For<IQuizRunService>().UseAsync(service =>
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
            await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.DeleteRun(run.Id, cancellationToken));
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось удалить группу: {FormatExceptionDetail(ex)}");
    }

    internal List<QuizAttemptSummary> OrderSummariesForDisplay(
        IReadOnlyList<QuizAttemptSummary> summaries)
    {
        if (!RunsController.IsAllRunsSelected)
        {
            return summaries.OrderByDescending(item => item.OpenedAt).ToList();
        }

        return summaries
            .OrderBy(item => RunsController.GetRunDisplayOrder(item.RunId))
            .ThenByDescending(item => item.OpenedAt)
            .ToList();
    }

    internal void ApplyRowRunActions()
    {
        var allRuns = RunsController.IsAllRunsSelected;
        Guid? previousRunId = null;
        var indexInGroup = 0;
        var index = 0;
        foreach (var row in Attempts)
        {
            if (!allRuns)
            {
                ClearRowGroup(row);
                row.IsAlternateRow = (index++ & 1) == 1;
                continue;
            }

            row.RunLabel = RunsController.LabelFor(row.RunId);
            var isNewGroup = previousRunId != row.RunId;
            row.ShowRunGroupHeader = isNewGroup;
            row.IsRunGroupActive = isNewGroup && RunsController.IsRunActive(row.RunId);
            if (isNewGroup)
            {
                indexInGroup = 0;
                row.RunGroupHeaderText = FormatGroupHeaderText(row.RunId);
            }

            row.IsAlternateRow = (indexInGroup++ & 1) == 1;
            previousRunId = row.RunId;
        }

        Selection.Reconcile(Attempts);
    }

    private string FormatGroupHeaderText(Guid runId)
    {
        var count = RunsController.GetRun(runId)?.AttemptCount
            ?? Attempts.Count(item => item.RunId == runId);
        return $"{RunsController.LabelFor(runId)} · {count}";
    }

    private static void ClearRowGroup(QuizAttemptRowViewModel row)
    {
        row.RunLabel = null;
        row.ShowRunGroupHeader = false;
        row.RunGroupHeaderText = null;
        row.IsRunGroupActive = false;
    }

    private Guid? CurrentQuizId
    {
        get
        {
            lock (_gate)
            {
                return _disposed ? null : _quizId;
            }
        }
    }

}
