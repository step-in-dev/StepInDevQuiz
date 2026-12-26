using System.Collections.ObjectModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal static class AttemptPanelRunStateHelper
{
    public const string CollectionDisabledEmptyMessage =
        "В режиме «Практика» результаты не собираются.";

    public static string EmptyMessageForCurrentSelection(QuizRunsController runsController)
    {
        if (runsController.SelectedRun is { IsActive: true } run
            && !string.IsNullOrWhiteSpace(run.Name))
        {
            return $"В группе «{run.Name.Trim()}» пока нет попыток. Новые попытки учеников появятся здесь.";
        }

        return "Пока нет попыток.";
    }

    public static List<T> OrderByRunDisplayOrder<T>(
        IReadOnlyList<T> summaries,
        QuizRunsController runsController,
        Func<T, Guid> runIdSelector,
        Func<T, DateTimeOffset> openedAtSelector)
    {
        if (!runsController.IsAllRunsSelected)
        {
            return summaries.OrderByDescending(openedAtSelector).ToList();
        }

        return summaries
            .OrderBy(item => runsController.GetRunDisplayOrder(runIdSelector(item)))
            .ThenByDescending(openedAtSelector)
            .ToList();
    }

    public static void ApplyRowRunState<TRow>(
        ObservableCollection<TRow> attempts,
        QuizRunsController runsController,
        QuizAttemptSelectionController selection)
        where TRow : class, IAttemptRowItem
    {
        var allRuns = runsController.IsAllRunsSelected;
        Guid? previousRunId = null;
        var indexInGroup = 0;
        var index = 0;
        foreach (var row in attempts)
        {
            if (!allRuns)
            {
                row.RunLabel = null;
                row.ShowRunGroupHeader = false;
                row.RunGroupHeaderText = null;
                row.IsRunGroupActive = false;
                row.IsAlternateRow = (index++ & 1) == 1;
                continue;
            }

            row.RunLabel = runsController.LabelFor(row.RunId);
            var isNewGroup = previousRunId != row.RunId;
            row.ShowRunGroupHeader = isNewGroup;
            row.IsRunGroupActive = isNewGroup && runsController.IsRunActive(row.RunId);
            if (isNewGroup)
            {
                indexInGroup = 0;
                var count = runsController.GetRun(row.RunId)?.AttemptCount
                    ?? attempts.Count(item => item.RunId == row.RunId);
                row.RunGroupHeaderText = $"{runsController.LabelFor(row.RunId)} · {count}";
            }

            row.IsAlternateRow = (indexInGroup++ & 1) == 1;
            previousRunId = row.RunId;
        }

        selection.Reconcile(attempts);
    }

    public static async Task RunPollLoopAsync(
        Func<CancellationToken, Task> syncAsync,
        CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            await syncAsync(cancellationToken);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await syncAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // disposed
        }
    }

    public static string FormatLoadError(Exception ex) =>
        $"Не удалось загрузить попытки: {FormatExceptionDetail(ex)}";

    public static string FormatExceptionDetail(Exception ex) =>
        string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message.Trim();

    public static string FormatMoveError(int requestedCount, Exception ex) =>
        requestedCount == 1
            ? $"Не удалось перенести результат: {FormatExceptionDetail(ex)}"
            : $"Не удалось перенести результаты: {FormatExceptionDetail(ex)}";

    public static string FormatMoveToast(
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
