using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Pure multi-selection state for the results table: hover checkboxes toggle
/// rows and Shift+click extends from an anchor row. Selection survives poll
/// refreshes by attempt id, even when a row instance is replaced
/// (Opened → Submitted).
/// </summary>
public sealed partial class QuizAttemptSelectionController : ViewModelBase
{
    private readonly HashSet<Guid> _selectedIds = [];
    private Guid? _anchorId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyPropertyChangedFor(nameof(SelectionSummaryText))]
    public partial int SelectedCount { get; private set; }

    [ObservableProperty]
    public partial bool? SelectAllState { get; private set; } = false;

    public bool HasSelection => SelectedCount > 0;

    public string SelectionSummaryText => $"Выбрано: {SelectedCount}";

    public IReadOnlyList<Guid> GetSelectedIds(IReadOnlyList<QuizAttemptRowViewModel> attempts) =>
        attempts.Where(row => _selectedIds.Contains(row.Id)).Select(row => row.Id).ToList();

    public void ToggleRow(
        QuizAttemptRowViewModel row,
        IReadOnlyList<QuizAttemptRowViewModel> attempts,
        bool isShiftHeld)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (isShiftHeld && TryToggleRange(row, attempts))
        {
            SyncState(attempts);
            return;
        }

        var selected = !_selectedIds.Contains(row.Id);
        SetRowSelected(row, selected);
        _anchorId = row.Id;
        SyncState(attempts);
    }

    public void ToggleAll(
        IReadOnlyList<QuizAttemptRowViewModel> attempts)
    {
        if (attempts.Count == 0)
        {
            return;
        }

        var selectAll = !attempts.All(row => _selectedIds.Contains(row.Id));
        foreach (var row in attempts)
        {
            SetRowSelected(row, selectAll);
        }

        _anchorId = selectAll ? attempts[0].Id : null;
        SyncState(attempts);
    }

    public void Clear(IReadOnlyList<QuizAttemptRowViewModel> attempts)
    {
        _selectedIds.Clear();
        _anchorId = null;
        foreach (var row in attempts)
        {
            row.IsSelected = false;
        }

        SelectedCount = 0;
        SelectAllState = false;
    }

    public void Forget(
        IReadOnlyList<Guid> attemptIds,
        IReadOnlyList<QuizAttemptRowViewModel> attempts)
    {
        foreach (var id in attemptIds)
        {
            _selectedIds.Remove(id);
        }

        if (_anchorId is Guid anchorId && attemptIds.Contains(anchorId))
        {
            _anchorId = null;
        }

        foreach (var row in attempts)
        {
            row.IsSelected = _selectedIds.Contains(row.Id);
        }

        SyncState(attempts);
    }

    public void Reconcile(
        IReadOnlyList<QuizAttemptRowViewModel> attempts)
    {
        var visibleIds = attempts.Select(row => row.Id).ToHashSet();
        _selectedIds.IntersectWith(visibleIds);
        if (_anchorId is Guid anchor && !visibleIds.Contains(anchor))
        {
            _anchorId = null;
        }

        foreach (var row in attempts)
        {
            row.IsSelected = _selectedIds.Contains(row.Id);
        }

        SyncState(attempts);
    }

    /// <summary>
    /// Groups a move may target: every run omitted only when all target rows
    /// already belong to it (e.g. a mixed selection in «Все» can go anywhere).
    /// </summary>
    public static IReadOnlyList<QuizRunOptionViewModel> BuildMoveTargetsFor(
        IReadOnlyList<QuizAttemptRowViewModel> targets,
        IReadOnlyList<QuizRunSummary> runs)
    {
        if (targets.Count == 0)
        {
            return [];
        }

        var sourceRunIds = targets.Select(row => row.RunId).Distinct().ToList();
        return runs
            .Where(run => sourceRunIds.Any(sourceId => sourceId != run.Id))
            .Select(QuizRunOptionViewModel.FromRun)
            .ToList();
    }

    private bool TryToggleRange(QuizAttemptRowViewModel row, IReadOnlyList<QuizAttemptRowViewModel> attempts)
    {
        if (_anchorId is not Guid anchorId)
        {
            return false;
        }

        var anchorIndex = IndexOf(attempts, anchorId);
        var clickedIndex = IndexOf(attempts, row.Id);
        if (anchorIndex < 0 || clickedIndex < 0)
        {
            return false;
        }

        var targetState = !row.IsSelected;
        var from = Math.Min(anchorIndex, clickedIndex);
        var to = Math.Max(anchorIndex, clickedIndex);
        for (var i = from; i <= to; i++)
        {
            SetRowSelected(attempts[i], targetState);
        }

        return true;
    }

    private void SetRowSelected(QuizAttemptRowViewModel row, bool selected)
    {
        if (selected)
        {
            _selectedIds.Add(row.Id);
        }
        else
        {
            _selectedIds.Remove(row.Id);
        }

        row.IsSelected = selected;
    }

    private void SyncState(
        IReadOnlyList<QuizAttemptRowViewModel> attempts)
    {
        SelectedCount = _selectedIds.Count;
        SelectAllState = ComputeSelectAllState(attempts);
    }

    private bool? ComputeSelectAllState(IReadOnlyList<QuizAttemptRowViewModel> attempts)
    {
        if (attempts.Count == 0)
        {
            return false;
        }

        var selectedVisible = attempts.Count(row => _selectedIds.Contains(row.Id));
        if (selectedVisible == 0)
        {
            return false;
        }

        return selectedVisible == attempts.Count ? true : null;
    }

    private static int IndexOf(IReadOnlyList<QuizAttemptRowViewModel> attempts, Guid attemptId)
    {
        for (var i = 0; i < attempts.Count; i++)
        {
            if (attempts[i].Id == attemptId)
            {
                return i;
            }
        }

        return -1;
    }
}
