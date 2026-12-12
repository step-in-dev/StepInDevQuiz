using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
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

    private RunSplitGapDetector.SplitGapSuggestion? _splitGapSuggestion;
    private readonly HashSet<(Guid RunId, Guid PivotAttemptId)> _dismissedGapKeys = [];

    [ObservableProperty]
    public partial bool ShowSplitGapHint { get; set; }

    [ObservableProperty]
    public partial string SplitGapHintText { get; set; } = string.Empty;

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
            UpdateSplitGapHint();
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

    [RelayCommand]
    private async Task SplitAttemptAsync(QuizAttemptRowViewModel? row)
    {
        if (row is null || _disposed || !CanSplitRow(row))
        {
            return;
        }

        var movedCount = CountAttemptsFrom(row);
        var name = await PromptRunNameAsync(
            "Отделить в новую группу",
            $"Перенести {movedCount} {RussianCopy.Plural(movedCount, "попытку", "попытки", "попыток")} (от «{row.FullName}» и новее) в новую группу. Название (необязательно):",
            string.Empty,
            "Например, 8А (2 гр.)",
            QuizRun.NameMaxLength,
            true);
        if (name is null || _disposed)
        {
            return;
        }

        await RunWithErrorToastAsync(async cancellationToken =>
        {
            var result = await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.SplitFromAttempt(row.Id, name.Trim(), cancellationToken));
            RunsController.Select(result.NewRun.Id);
            await SyncFromEditorAsync(cancellationToken);
        }, ex => $"Не удалось отделить результат: {FormatExceptionDetail(ex)}");
    }

    [RelayCommand]
    private async Task SplitFromGapHintAsync()
    {
        if (_splitGapSuggestion is not { } suggestion)
        {
            return;
        }

        var row = Attempts.FirstOrDefault(item => item.Id == suggestion.PivotAttemptId);
        if (row is not null)
        {
            await SplitAttemptAsync(row);
        }
    }

    [RelayCommand]
    private void DismissSplitGapHint()
    {
        if (_splitGapSuggestion is { } suggestion)
        {
            _dismissedGapKeys.Add((suggestion.RunId, suggestion.PivotAttemptId));
        }

        ClearSplitGapHint();
    }

    internal bool CanSplitRow(QuizAttemptRowViewModel row)
    {
        if (row.RunId == Guid.Empty)
        {
            return false;
        }

        var moved = CountAttemptsFrom(row);
        var totalInRun = Attempts.Count(item => item.RunId == row.RunId);
        return moved >= 1 && moved < totalInRun;
    }

    internal int CountAttemptsFrom(QuizAttemptRowViewModel row) =>
        Attempts.Count(item => item.RunId == row.RunId && item.OpenedAt >= row.OpenedAt);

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

    private static Dictionary<Guid, (int Moved, int Total)> ComputeSplitCounts(
        ObservableCollection<QuizAttemptRowViewModel> attempts)
    {
        var result = new Dictionary<Guid, (int Moved, int Total)>(attempts.Count);
        var byRun = new Dictionary<Guid, List<QuizAttemptRowViewModel>>();
        foreach (var row in attempts)
        {
            if (row.RunId == Guid.Empty)
            {
                continue;
            }

            if (!byRun.TryGetValue(row.RunId, out var list))
            {
                list = [];
                byRun[row.RunId] = list;
            }

            list.Add(row);
        }

        foreach (var list in byRun.Values)
        {
            list.Sort((a, b) => b.OpenedAt.CompareTo(a.OpenedAt));
            var total = list.Count;
            var i = 0;
            while (i < total)
            {
                var openedAt = list[i].OpenedAt;
                var end = i;
                while (end + 1 < total && list[end + 1].OpenedAt == openedAt)
                {
                    end++;
                }

                var moved = end + 1;
                for (var k = i; k <= end; k++)
                {
                    result[list[k].Id] = (moved, total);
                }

                i = end + 1;
            }
        }

        return result;
    }

    internal void ApplyRowRunActions()
    {
        var splitCounts = ComputeSplitCounts(Attempts);
        var allRuns = RunsController.IsAllRunsSelected;
        Guid? previousRunId = null;
        var indexInGroup = 0;
        var index = 0;
        foreach (var row in Attempts)
        {
            var canSplit = splitCounts.TryGetValue(row.Id, out var counts)
                && counts.Moved >= 1 && counts.Moved < counts.Total;
            row.CanSplit = canSplit;
            row.SplitMenuHeader = canSplit
                ? FormatSplitMenuHeader(row, counts.Moved)
                : "Отделить в новую группу…";
            row.CanMoveToRun = row.RunId != Guid.Empty;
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

        Selection.Reconcile(Attempts, RunsController.Summaries);
        UpdateSplitGapHint();
    }

    internal void UpdateSplitGapHint()
    {
        if (RunsController.IsAllRunsSelected || RunsController.SelectedRun is not { } selected)
        {
            ClearSplitGapHint();
            return;
        }

        var suggestion = RunSplitGapDetector.Detect(selected.Id, Attempts);
        if (suggestion is null || IsDismissedGap(suggestion))
        {
            ClearSplitGapHint();
            return;
        }

        _splitGapSuggestion = suggestion;
        var time = suggestion.PivotOpenedAt.ToLocalTime()
            .ToString("HH:mm", CultureInfo.CurrentCulture);
        SplitGapHintText =
            $"Похоже, с {time} началась новая группа ({suggestion.MovedCount} {RussianCopy.Plural(suggestion.MovedCount, "попытка", "попытки", "попыток")}).";
        ShowSplitGapHint = true;
    }

    internal void ResetSplitGapHint()
    {
        _dismissedGapKeys.Clear();
        Selection.Clear(Attempts);
        ClearSplitGapHint();
    }

    private void ClearSplitGapHint()
    {
        _splitGapSuggestion = null;
        ShowSplitGapHint = false;
        SplitGapHintText = string.Empty;
    }

    private bool IsDismissedGap(RunSplitGapDetector.SplitGapSuggestion suggestion) =>
        _dismissedGapKeys.Contains((suggestion.RunId, suggestion.PivotAttemptId));

    private static string FormatSplitMenuHeader(QuizAttemptRowViewModel row, int moved)
    {
        var time = row.OpenedAt.ToLocalTime().ToString("HH:mm", CultureInfo.CurrentCulture);
        return $"Отделить {moved} {RussianCopy.Plural(moved, "попытку", "попытки", "попыток")} (с {time} и новее) в новую группу…";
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
