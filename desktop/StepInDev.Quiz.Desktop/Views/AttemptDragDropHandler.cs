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
/// Drag-and-drop of student rows onto group chips, group dividers in «Все»,
/// and «+ Новая группа». Mirrors <c>LibraryTreeView</c>: a 6px threshold so
/// plain clicks still open answers, a floating dark pill tooltip, and
/// <c>.drop-target</c> accent highlights on valid targets.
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
    private IReadOnlyList<Guid> _activeSourceRunIds = [];
    private string? _activeDragTitle;
    private Control? _lastDropTargetControl;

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

        if (!TryResolveDropTarget(hit, out var target))
        {
            e.DragEffects = DragDropEffects.None;
            ClearDropTargetClass();
            _dragTooltipOverlay.Show(
                _activeDragTitle!, string.Empty, e.GetPosition(_dragOverlayHost), _dragOverlayHost.Bounds.Size);
            return;
        }

        ApplyDropTargetClass(target);
        _dragTooltipOverlay.Show(
            _activeDragTitle!, target.Subtitle, e.GetPosition(_dragOverlayHost), _dragOverlayHost.Bounds.Size);
        e.DragEffects = target.IsAllowed ? DragDropEffects.Move : DragDropEffects.None;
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

        target = default;
        return false;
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
        return new AttemptDropTarget(divider, targetRunId, IsNewRun: false, allowed, subtitle);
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
        ClearDropTargetClass();
        if (target is { IsAllowed: true, Control: Control control })
        {
            control.Classes.Add("drop-target");
            _lastDropTargetControl = control;
        }
    }

    private void ClearDropTargetClass()
    {
        _lastDropTargetControl?.Classes.Remove("drop-target");
        _lastDropTargetControl = null;
    }

    private void ClearDragState()
    {
        _dragStart = null;
        _dragPress = null;
        _pressedRow = null;
    }

    private void EndActiveDrag()
    {
        _activeDraggedIds = null;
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
    string Subtitle);
