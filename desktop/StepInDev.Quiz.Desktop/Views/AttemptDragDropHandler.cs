using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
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

    private static readonly Vector TooltipOffset = new(16, 12);

    private readonly QuizAttemptsPanelView _owner;
    private readonly ItemsControl _attemptsList;
    private readonly Border _dropHost;
    private readonly Panel _dragOverlayHost;
    private readonly Border _dragTooltip;
    private readonly TextBlock _dragTooltipTitle;
    private readonly TextBlock _dragTooltipSubtitle;
    private readonly QuizRunsStripView _runsStrip;

    private Point? _dragStart;
    private PointerPressedEventArgs? _dragPress;
    private QuizAttemptRowViewModel? _pressedRow;
    private IReadOnlyList<Guid>? _activeDraggedIds;
    private IReadOnlyList<Guid> _activeSourceRunIds = [];
    private string? _activeDragTitle;
    private Control? _lastDropTargetControl;
    private Size _dragTooltipSize;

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
        _dragTooltip = owner.FindControl<Border>("DragTooltip")
            ?? throw new InvalidOperationException("DragTooltip не найден.");
        _dragTooltipTitle = owner.FindControl<TextBlock>("DragTooltipTitle")
            ?? throw new InvalidOperationException("DragTooltipTitle не найден.");
        _dragTooltipSubtitle = owner.FindControl<TextBlock>("DragTooltipSubtitle")
            ?? throw new InvalidOperationException("DragTooltipSubtitle не найден.");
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
        UpdateDragTooltip(_activeDragTitle!, string.Empty, forceMeasure: true);
        PositionDragTooltip(e.GetPosition(_dragOverlayHost));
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
            HideDragTooltip();
            return;
        }

        if (!TryResolveDropTarget(hit, out var target))
        {
            e.DragEffects = DragDropEffects.None;
            ClearDropTargetClass();
            UpdateDragTooltip(_activeDragTitle!, string.Empty);
            PositionDragTooltip(e.GetPosition(_dragOverlayHost));
            return;
        }

        ApplyDropTargetClass(target);
        UpdateDragTooltip(_activeDragTitle!, target.Subtitle);
        PositionDragTooltip(e.GetPosition(_dragOverlayHost));
        e.DragEffects = target.IsAllowed ? DragDropEffects.Move : DragDropEffects.None;
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        ClearDropTargetClass();
        HideDragTooltip();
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
            && chip.RunId is Guid chipRunId
            && border.Classes.Contains("run-chip"))
        {
            target = ChipTarget(border, chip, chipRunId);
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
        HideDragTooltip();
    }

    private static string NewRunTitle(int count, string? dragTitle) =>
        count == 1
            ? $"Новая группа для «{dragTitle}»"
            : $"Новая группа ({count} {ResultsWord(count)})";

    private static string ResultsWord(int count)
    {
        var mod10 = count % 10;
        var mod100 = count % 100;
        if (mod10 == 1 && mod100 != 11)
        {
            return "результат";
        }

        return mod10 is >= 2 and <= 4 && mod100 is < 12 or > 14
            ? "результата"
            : "результатов";
    }

    private void UpdateDragTooltip(string title, string subtitle, bool forceMeasure = false)
    {
        var textChanged = _dragTooltipTitle.Text != title || _dragTooltipSubtitle.Text != subtitle;
        if (textChanged)
        {
            _dragTooltipTitle.Text = title;
            _dragTooltipSubtitle.Text = subtitle;
        }

        var shouldMeasure = forceMeasure;
        if (!_dragTooltip.IsVisible)
        {
            _dragTooltip.IsVisible = true;
            shouldMeasure = true;
        }

        if (shouldMeasure || textChanged)
        {
            _dragTooltip.Measure(Size.Infinity);
            _dragTooltip.Arrange(new Rect(_dragTooltip.DesiredSize));
            _dragTooltipSize = _dragTooltip.DesiredSize;
        }
    }

    private void HideDragTooltip()
    {
        _dragTooltip.IsVisible = false;
        _dragTooltipSize = default;
    }

    private void PositionDragTooltip(Point pointerInHost)
    {
        var transform = (TranslateTransform)_dragTooltip.RenderTransform!;
        var x = pointerInHost.X + TooltipOffset.X;
        var y = pointerInHost.Y + TooltipOffset.Y;
        var size = _dragTooltipSize;
        if (size == default && _dragTooltip.Bounds is { Width: > 0, Height: > 0 } bounds)
        {
            size = bounds.Size;
        }

        var hostWidth = _dragOverlayHost.Bounds.Width;
        var hostHeight = _dragOverlayHost.Bounds.Height;
        if (hostWidth > 0 && size.Width > 0)
        {
            x = Math.Clamp(x, 0, Math.Max(0, hostWidth - size.Width));
        }

        if (hostHeight > 0 && size.Height > 0)
        {
            y = Math.Clamp(y, 0, Math.Max(0, hostHeight - size.Height));
        }

        transform.X = x;
        transform.Y = y;
    }
}

internal readonly record struct AttemptDropTarget(
    Control? Control,
    Guid? TargetRunId,
    bool IsNewRun,
    bool IsAllowed,
    string Subtitle);
