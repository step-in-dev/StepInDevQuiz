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
        RunsController.AttachCommands(SelectRunByIdCommand);
        RunsController.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(QuizRunsController.TotalAttemptCount)
                or nameof(QuizRunsController.SelectedBadgeText))
            {
                NotifyTabHeaderChanged();
            }

            if (args.PropertyName is nameof(QuizRunsController.ShowClearAllAttempts)
                or nameof(QuizRunsController.RunCount)
                or nameof(QuizRunsController.HasRuns))
            {
                OnPropertyChanged(nameof(ShowOverflow));
            }

            if (args.PropertyName is nameof(QuizRunsController.SelectedRunId)
                or nameof(QuizRunsController.IsAllRunsSelected))
            {
                Selection.Clear(Attempts);
                NotifyTabHeaderChanged();
                UpdateSplitGapHint();
                if (Attempts.Count == 0)
                {
                    EmptyMessage = EmptyMessageForCurrentSelection();
                }
            }
        };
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

        try
        {
            var created = await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.StartNewRun(quizId.Value, name?.Trim(), _lifetime.Token));
            RunsController.Select(created.Id);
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
                $"Не удалось создать группу: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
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

        try
        {
            await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.RenameRun(run.Id, name.Trim(), _lifetime.Token));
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
                $"Не удалось переименовать группу: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
    }

    [RelayCommand]
    private async Task SetActiveRunAsync(Guid? runId)
    {
        var run = RunsController.GetRun(runId ?? RunsController.SelectedRunId);
        if (run is null || _disposed)
        {
            return;
        }

        try
        {
            await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.SetActiveRun(run.Id, _lifetime.Token));
            RunsController.Select(run.Id);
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
                $"Не удалось сделать группу текущей: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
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

        try
        {
            await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.DeleteRun(run.Id, _lifetime.Token));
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
                $"Не удалось удалить группу: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
    }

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
    private async Task SplitAttemptAsync(QuizAttemptRowViewModel? row)
    {
        if (row is null || _disposed || !CanSplitRow(row))
        {
            return;
        }

        var movedCount = CountAttemptsFrom(row);
        var name = await PromptRunNameAsync(
            "Отделить в новую группу",
            $"Перенести {movedCount} {AttemptsWord(movedCount)} (от «{row.FullName}» и новее) в новую группу. Название (необязательно):",
            string.Empty,
            "Например, 8А (2 гр.)",
            QuizRun.NameMaxLength,
            true);
        if (name is null || _disposed)
        {
            return;
        }

        try
        {
            var result = await _shell.Services.For<IQuizRunService>().UseAsync(service =>
                service.SplitFromAttempt(row.Id, name.Trim(), _lifetime.Token));
            RunsController.Select(result.NewRun.Id);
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
                $"Не удалось отделить результат: {FormatExceptionDetail(ex)}",
                NotificationType.Error);
        }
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

    internal void ApplyRowRunActions()
    {
        var allRuns = RunsController.IsAllRunsSelected;
        Guid? previousRunId = null;
        var indexInGroup = 0;
        var index = 0;
        foreach (var row in Attempts)
        {
            row.CanSplit = CanSplitRow(row);
            row.SplitMenuHeader = row.CanSplit
                ? FormatSplitMenuHeader(row)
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
            $"Похоже, с {time} началась новая группа ({suggestion.MovedCount} {AttemptsWord(suggestion.MovedCount, nominative: true)}).";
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

    private string FormatSplitMenuHeader(QuizAttemptRowViewModel row)
    {
        var moved = CountAttemptsFrom(row);
        var time = row.OpenedAt.ToLocalTime().ToString("HH:mm", CultureInfo.CurrentCulture);
        return $"Отделить {moved} {AttemptsWord(moved)} (с {time} и новее) в новую группу…";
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

    private static string AttemptsWord(int count, bool nominative = false)
    {
        var mod10 = count % 10;
        var mod100 = count % 100;
        if (mod10 == 1 && mod100 != 11)
        {
            return nominative ? "попытка" : "попытку";
        }

        return mod10 is >= 2 and <= 4 && mod100 is < 12 or > 14
            ? "попытки"
            : "попыток";
    }
}
