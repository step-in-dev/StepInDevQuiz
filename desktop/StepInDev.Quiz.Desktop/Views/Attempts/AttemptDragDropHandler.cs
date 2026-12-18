using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Drag-and-drop of student rows onto group chips, group dividers and student
/// rows of another group in «Все», and «+ Новая группа». Mirrors <c>LibraryTreeView</c>:
/// a 6px threshold so plain clicks still open answers, a floating dark pill tooltip,
/// and <c>.drop-target</c> accents (whole target group when hovering its divider/rows).
/// </summary>
public sealed class AttemptDragDropHandler
{
    private static readonly DataFormat<string> AttemptIdsFormat =
        DataFormat.CreateStringApplicationFormat("x-stepindev-attempt-ids");

    private readonly QuizAttemptsPanelView _owner;
    private readonly ItemsControl _attemptsList;
    private readonly Border _dropHost;
    private readonly Panel _dragOverlayHost;
    private readonly DragTooltipOverlay _dragTooltipOverlay;
    private readonly QuizRunsStripView _runsStrip;

    private Point? _dragStart;
    private PointerPressedEventArgs? _dragPress;
    private QuizAttemptRowViewModel? _pressedRow;
    private IReadOnlyList<Guid>? _activeDraggedIds;
    private HashSet<Guid> _activeDraggedIdSet = [];
    private IReadOnlyList<Guid> _activeSourceRunIds = [];
    private string? _activeDragTitle;
    private readonly List<Control> _highlightedControls = [];
    private Control? _highlightedSingleControl;
    private Guid? _highlightedGroupRunId;
    private int _highlightedItemCount;

    public AttemptDragDropHandler(QuizAttemptsPanelView owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
        _attemptsList = owner.FindControl<ItemsControl>("AttemptsList")
            ?? throw new InvalidOperationException("AttemptsList не найден.");
        _dropHost = owner.FindControl<Border>("DropHost")
            ?? throw new InvalidOperationException("DropHost не найден.");
        _dragOverlayHost = owner.FindControl<Panel>("DragOverlayHost")
            ?? throw new InvalidOperationException("DragOverlayHost не найден.");
        _dragTooltipOverlay = owner.FindControl<DragTooltipOverlay>("DragTooltipOverlay")
            ?? throw new InvalidOperationException("DragTooltipOverlay не найден.");
        _runsStrip = owner.FindControl<QuizRunsStripView>("RunsStrip")
            ?? throw new InvalidOperationException("RunsStrip не найден.");

        _attemptsList.AddHandler(
            InputElement.PointerPressedEvent, OnPointerPressed, handledEventsToo: true);
        _attemptsList.AddHandler(
            InputElement.PointerMovedEvent, OnPointerMoved, handledEventsToo: true);
        _attemptsList.AddHandler(
            InputElement.PointerReleasedEvent, OnPointerReleased, handledEventsToo: true);
        _dropHost.AddHandler(DragDrop.DragEnterEvent, OnDragOver);
        _dropHost.AddHandler(DragDrop.DragOverEvent, OnDragOver);
        _dropHost.AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        _dropHost.AddHandler(DragDrop.DropEvent, OnDrop);
    }

    internal void BeginActiveDrag(IReadOnlyList<QuizAttemptRowViewModel> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        _activeDraggedIds = rows.Select(row => row.Id).ToList();
        _activeDraggedIdSet = rows.Select(row => row.Id).ToHashSet();
        _activeSourceRunIds = rows.Select(row => row.RunId).Distinct().ToList();
        _activeDragTitle = rows.Count == 1
            ? rows[0].FullName
            : $"Выбрано: {rows.Count}";
    }

    internal bool TryResolveDropTarget(Visual hit, out AttemptDropTarget target)
    {
        target = default;
        if (_activeDraggedIds is null || _owner.DataContext is not QuizAttemptsPanelViewModel panel)
        {
            return false;
        }

        for (var visual = hit; visual is not null; visual = visual.GetVisualParent())
        {
            if (TryResolveFromVisual(visual, panel, out target))
            {
                return true;
            }
        }

        return false;
    }

    internal async Task DropOnTargetAsync(AttemptDropTarget target)
    {
        var ids = _activeDraggedIds;
        var title = _activeDragTitle;
        EndActiveDrag();
        if (ids is null || _owner.DataContext is not QuizAttemptsPanelViewModel panel)
        {
            return;
        }

        if (target.IsNewRun)
        {
            // Defer until the native drag loop has finished unwinding, or the
            // light-dismiss flyout can be swallowed by drag teardown.
            var newRunTitle = NewRunTitle(ids.Count, title);
            Dispatcher.UIThread.Post(() => _runsStrip.OpenNewRunFlyoutForMove(ids, newRunTitle));
            return;
        }

        if (target.TargetRunId is Guid targetRunId)
        {
            await panel.MoveAttemptsToRunAsync(ids, targetRunId);
        }
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        ClearDragState();
        if (_owner.DataContext is not QuizAttemptsPanelViewModel || !IsDragStart(e))
        {
            return;
        }

        if (FindRow(e.Source as Visual) is not QuizAttemptRowViewModel row)
        {
            return;
        }

        _dragStart = e.GetPosition(_attemptsList);
        _dragPress = e;
        _pressedRow = row;
    }

    private bool IsDragStart(PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(_attemptsList);
        if (point.Properties.IsRightButtonPressed || !point.Properties.IsLeftButtonPressed)
        {
            return false;
        }

        if (e.KeyModifiers.HasFlag(KeyModifiers.Control)
            || e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            return false;
        }

        return !HasInteractiveAncestor(e.Source as Visual);
    }

    private async void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragStart is null || _pressedRow is null || _dragPress is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(_attemptsList).Properties.IsLeftButtonPressed)
        {
            ClearDragState();
            return;
        }

        var delta = e.GetPosition(_attemptsList) - _dragStart.Value;
        if (Math.Abs(delta.X) < 6 && Math.Abs(delta.Y) < 6)
        {
            return;
        }

        if (_owner.DataContext is not QuizAttemptsPanelViewModel panel)
        {
            ClearDragState();
            return;
        }

        var rows = panel.ResolveActionRows(_pressedRow);
        var press = _dragPress;
        ClearDragState();
        if (rows.Count == 0)
        {
            return;
        }

        BeginActiveDrag(rows);
        _dragTooltipOverlay.Show(
            _activeDragTitle!, string.Empty, e.GetPosition(_dragOverlayHost), _dragOverlayHost.Bounds.Size, forceMeasure: true);
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.Create(
            AttemptIdsFormat,
            string.Join(";", _activeDraggedIds!.Select(id => id.ToString("N")))));
        try
        {
            await DragDrop.DoDragDropAsync(press, transfer, DragDropEffects.Move);
        }
        finally
        {
            EndActiveDrag();
        }
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e) => ClearDragState();

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        var hit = HitVisual(e);
        if (!HasActiveDrag(e.DataTransfer) || hit is null)
        {
            e.DragEffects = DragDropEffects.None;
            ClearDropTargetClass();
            _dragTooltipOverlay.Hide();
            return;
        }

        e.DragEffects = UpdateDragOverPreview(hit, e.GetPosition(_dragOverlayHost));
    }

    internal DragDropEffects UpdateDragOverPreview(Visual hit, Point pointerInOverlay)
    {
        var title = _activeDragTitle ?? string.Empty;
        if (!TryResolveDropTarget(hit, out var target))
        {
            ClearDropTargetClass();
            _dragTooltipOverlay.Show(
                title, string.Empty, pointerInOverlay, _dragOverlayHost.Bounds.Size);
            return DragDropEffects.None;
        }

        ApplyDropTargetClass(target);
        _dragTooltipOverlay.Show(
            title, target.Subtitle, pointerInOverlay, _dragOverlayHost.Bounds.Size);
        return target.IsAllowed ? DragDropEffects.Move : DragDropEffects.None;
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        ClearDropTargetClass();
        _dragTooltipOverlay.Hide();
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        var hit = HitVisual(e);
        if (!HasActiveDrag(e.DataTransfer) || hit is null
            || !TryResolveDropTarget(hit, out var target) || !target.IsAllowed)
        {
            EndActiveDrag();
            return;
        }

        await DropOnTargetAsync(target);
    }

    private bool TryResolveFromVisual(
        Visual visual,
        QuizAttemptsPanelViewModel panel,
        out AttemptDropTarget target)
    {
        if (visual is Button { Name: "NewRunButton" } newRunButton)
        {
            target = new AttemptDropTarget(
                newRunButton, null, IsNewRun: true, IsAllowed: true, "Создать новую группу");
            return true;
        }

        if (visual is Border border
            && border.DataContext is QuizRunChipViewModel chip
            && chip.RunId != Guid.Empty
            && border.Classes.Contains("run-chip"))
        {
            target = ChipTarget(border, chip, chip.RunId);
            return true;
        }

        if (visual is Button divider
            && divider.Classes.Contains("run-group-divider")
            && divider.DataContext is QuizAttemptRowViewModel { RunId: var dividerRunId }
            && dividerRunId != Guid.Empty)
        {
            target = DividerTarget(divider, panel, dividerRunId);
            return true;
        }

        if (visual is Border { DataContext: QuizAttemptRowViewModel row } attemptBorder
            && attemptBorder.Classes.Contains("attempt-item"))
        {
            return TryResolveAttemptRowTarget(attemptBorder, row, panel, out target);
        }

        target = default;
        return false;
    }

    private bool TryResolveAttemptRowTarget(Border border, QuizAttemptRowViewModel row,
        QuizAttemptsPanelViewModel panel, out AttemptDropTarget target)
    {
        if (!panel.RunsController.IsAllRunsSelected
            || !IsAllowedFor(row.RunId)
            || _activeDraggedIdSet.Contains(row.Id))
        {
            target = default;
            return false;
        }

        target = new AttemptDropTarget(border, row.RunId, IsNewRun: false, IsAllowed: true,
            Subtitle: $"В группу «{panel.RunsController.LabelFor(row.RunId)}»", HighlightGroup: true);
        return true;
    }

    private AttemptDropTarget ChipTarget(Border border, QuizRunChipViewModel chip, Guid targetRunId)
    {
        var allowed = IsAllowedFor(targetRunId);
        var subtitle = allowed ? $"В группу «{chip.Label}»" : "Уже в этой группе";
        return new AttemptDropTarget(border, targetRunId, IsNewRun: false, allowed, subtitle);
    }

    private AttemptDropTarget DividerTarget(
        Button divider,
        QuizAttemptsPanelViewModel panel,
        Guid targetRunId)
    {
        var allowed = IsAllowedFor(targetRunId);
        var subtitle = allowed
            ? $"В группу «{panel.RunsController.LabelFor(targetRunId)}»"
            : "Уже в этой группе";
        return new AttemptDropTarget(divider, targetRunId, IsNewRun: false, allowed, subtitle, HighlightGroup: true);
    }

    private bool IsAllowedFor(Guid targetRunId) =>
        targetRunId != Guid.Empty
        && _activeSourceRunIds.Any(sourceId => sourceId != targetRunId);

    private Visual? HitVisual(DragEventArgs e) =>
        _dropHost.InputHitTest(e.GetPosition(_dropHost)) as Visual;

    private bool HasActiveDrag(IDataTransfer? dataTransfer) =>
        _activeDraggedIds is not null
        && _activeDragTitle is not null
        && dataTransfer is not null
        && dataTransfer.Contains(AttemptIdsFormat);

    private static QuizAttemptRowViewModel? FindRow(Visual? source)
    {
        for (var visual = source; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is Border border
                && border.Classes.Contains("attempt-item")
                && border.DataContext is QuizAttemptRowViewModel row)
            {
                return row;
            }
        }

        return null;
    }

    private static bool HasInteractiveAncestor(Visual? source)
    {
        for (var visual = source; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is Button or CheckBox or GridSplitter)
            {
                return true;
            }
        }

        return false;
    }

    private void ApplyDropTargetClass(AttemptDropTarget target)
    {
        if (!target.IsAllowed)
        {
            ClearDropTargetClass();
            return;
        }

        if (target is { HighlightGroup: true, TargetRunId: Guid groupRunId })
        {
            if (IsCurrentGroupHighlight(groupRunId))
            {
                return;
            }

            ClearDropTargetClass();
            HighlightGroup(groupRunId);
            return;
        }

        if (target.Control is Control control)
        {
            if (ReferenceEquals(_highlightedSingleControl, control)
                && _highlightedGroupRunId is null)
            {
                return;
            }

            ClearDropTargetClass();
            control.Classes.Add("drop-target");
            _highlightedControls.Add(control);
            _highlightedSingleControl = control;
        }
    }

    // Fast path is only valid while every highlighted control is still in the
    // visual tree: a poll can swap a row instance mid-drag without changing
    // the item count, leaving the fresh row unhighlighted until re-entry.
    private bool IsCurrentGroupHighlight(Guid groupRunId) =>
        _highlightedGroupRunId == groupRunId
        && _highlightedSingleControl is null
        && _highlightedItemCount == _attemptsList.ItemCount
        && _highlightedControls.All(control => control.IsAttachedToVisualTree());

    private void HighlightGroup(Guid targetRunId)
    {
        var controls = _attemptsList.GetVisualDescendants()
            .Where(descendant => IsGroupDividerFor(descendant, targetRunId)
                || IsAttemptItemFor(descendant, targetRunId))
            .Cast<Control>()
            .ToList();
        foreach (var control in controls)
        {
            control.Classes.Add("drop-target");
        }

        _highlightedControls.AddRange(controls);
        controls.OfType<Border>().LastOrDefault()?.Classes.Add("drop-target-last");
        _highlightedGroupRunId = targetRunId;
        _highlightedItemCount = _attemptsList.ItemCount;
    }

    private static bool IsGroupDividerFor(Visual visual, Guid runId) =>
        visual is Button { IsVisible: true, DataContext: QuizAttemptRowViewModel row } divider
        && row.RunId == runId
        && divider.Classes.Contains("run-group-divider");

    private static bool IsAttemptItemFor(Visual visual, Guid runId) =>
        visual is Border { DataContext: QuizAttemptRowViewModel row } border
        && row.RunId == runId
        && border.Classes.Contains("attempt-item");

    private void ClearDropTargetClass()
    {
        foreach (var classes in _highlightedControls.Select(control => control.Classes))
        {
            classes.Remove("drop-target");
            classes.Remove("drop-target-last");
        }

        _highlightedControls.Clear();
        _highlightedSingleControl = null;
        _highlightedGroupRunId = null;
        _highlightedItemCount = 0;
    }

    private void ClearDragState()
    {
        _dragStart = null;
        _dragPress = null;
        _pressedRow = null;
    }

    internal void EndActiveDrag()
    {
        _activeDraggedIds = null;
        _activeDraggedIdSet = [];
        _activeSourceRunIds = [];
        _activeDragTitle = null;
        ClearDropTargetClass();
        _dragTooltipOverlay.Hide();
    }

    private static string NewRunTitle(int count, string? dragTitle) =>
        count == 1
            ? $"Новая группа для «{dragTitle}»"
            : $"Новая группа ({count} {RussianCopy.Plural(count, "результат", "результата", "результатов")})";
}

internal readonly record struct AttemptDropTarget(
    Control? Control,
    Guid? TargetRunId,
    bool IsNewRun,
    bool IsAllowed,
    string Subtitle,
    bool HighlightGroup = false);
