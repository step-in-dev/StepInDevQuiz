using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Pure multi-selection state for the results table: hover checkboxes toggle
/// rows, Shift+click extends from an anchor row, and the move-target list is
/// rebuilt (signature-gated) from the current selection and group overview.
/// Selection survives poll refreshes by attempt id, even when a row instance
/// is replaced (Opened → Submitted).
/// </summary>
public sealed partial class QuizAttemptSelectionController : ViewModelBase
{
    private readonly HashSet<Guid> _selectedIds = [];
    private Guid? _anchorId;
    private string _targetsSignature = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyPropertyChangedFor(nameof(SelectionSummaryText))]
    public partial int SelectedCount { get; private set; }

    [ObservableProperty]
    public partial bool? SelectAllState { get; private set; } = false;

    public bool HasSelection => SelectedCount > 0;

    public string SelectionSummaryText => $"Выбрано: {SelectedCount}";

    public ObservableCollection<QuizRunMoveTargetViewModel> MoveTargetItems { get; } = [];

    public bool HasMoveTargets => MoveTargetItems.Count > 0;

    public IReadOnlyList<Guid> GetSelectedIds(IReadOnlyList<QuizAttemptRowViewModel> attempts) =>
        attempts.Where(row => _selectedIds.Contains(row.Id)).Select(row => row.Id).ToList();

    public void ToggleRow(
        QuizAttemptRowViewModel row,
        IReadOnlyList<QuizAttemptRowViewModel> attempts,
        IReadOnlyList<QuizRunSummary> runs,
        bool isShiftHeld)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (isShiftHeld && TryToggleRange(row, attempts))
        {
            SyncState(attempts, runs);
            return;
        }

        var selected = !_selectedIds.Contains(row.Id);
        SetRowSelected(row, selected);
        _anchorId = row.Id;
        SyncState(attempts, runs);
    }

    public void ToggleAll(
        IReadOnlyList<QuizAttemptRowViewModel> attempts,
        IReadOnlyList<QuizRunSummary> runs)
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
        SyncState(attempts, runs);
    }

    public void Clear(IReadOnlyList<QuizAttemptRowViewModel> attempts)
    {
        _selectedIds.Clear();
        _anchorId = null;
        _targetsSignature = string.Empty;
        foreach (var row in attempts)
        {
            row.IsSelected = false;
        }

        MoveTargetItems.Clear();
        SelectedCount = 0;
        SelectAllState = false;
        OnPropertyChanged(nameof(HasMoveTargets));
    }

    public void Forget(
        IReadOnlyList<Guid> attemptIds,
        IReadOnlyList<QuizAttemptRowViewModel> attempts,
        IReadOnlyList<QuizRunSummary> runs)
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

        SyncState(attempts, runs);
    }

    public void Reconcile(
        IReadOnlyList<QuizAttemptRowViewModel> attempts,
        IReadOnlyList<QuizRunSummary> runs)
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

        SyncState(attempts, runs);
    }

    /// <summary>
    /// Groups a move may target: every run omitted only when all target rows
    /// already belong to it (e.g. a mixed selection in «Все» can go anywhere).
    /// </summary>
    public static IReadOnlyList<QuizRunMoveTargetViewModel> BuildMoveTargetsFor(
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
            .Select(run => new QuizRunMoveTargetViewModel(
                run.Id,
                QuizRunsController.FormatLabel(run),
                run.AttemptCount,
                run.IsActive))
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
        IReadOnlyList<QuizAttemptRowViewModel> attempts,
        IReadOnlyList<QuizRunSummary> runs)
    {
        SelectedCount = _selectedIds.Count;
        SelectAllState = ComputeSelectAllState(attempts);
        RebuildMoveTargets(attempts, runs);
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

    private void RebuildMoveTargets(
        IReadOnlyList<QuizAttemptRowViewModel> attempts,
        IReadOnlyList<QuizRunSummary> runs)
    {
        var selectedRows = attempts.Where(row => _selectedIds.Contains(row.Id)).ToList();
        var signature = BuildTargetsSignature(selectedRows, runs);
        if (signature == _targetsSignature)
        {
            return;
        }

        _targetsSignature = signature;
        MoveTargetItems.Clear();
        foreach (var target in BuildMoveTargetsFor(selectedRows, runs))
        {
            MoveTargetItems.Add(target);
        }

        OnPropertyChanged(nameof(HasMoveTargets));
    }

    private static string BuildTargetsSignature(
        IReadOnlyList<QuizAttemptRowViewModel> selectedRows,
        IReadOnlyList<QuizRunSummary> runs)
    {
        var sources = string.Join(",", selectedRows
            .Select(row => row.RunId)
            .Distinct()
            .OrderBy(id => id));
        var runPart = string.Join(";", runs.Select(run =>
            $"{run.Id:N}|{run.Name}|{run.CreatedAt.Ticks}|{run.AttemptCount}|{run.IsActive}"));
        return $"{sources}#{runPart}";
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
