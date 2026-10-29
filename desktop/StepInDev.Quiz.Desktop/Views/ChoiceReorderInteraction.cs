using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Choice-row drag-and-drop reorder for the quiz editor choice list.
/// </summary>
internal sealed class ChoiceReorderInteraction
{
    private const double DragThreshold = 4;

    private static readonly DataFormat<string> ChoiceIdFormat =
        DataFormat.CreateStringApplicationFormat("x-stepindev-choice-id");

    private Point? _dragStart;
    private ChoiceEditorViewModel? _dragCandidate;
    private PointerPressedEventArgs? _dragPress;
    private IPointer? _dragPointer;
    private ChoiceEditorViewModel? _activeDragChoice;
    private Border? _draggingChoiceRow;
    private Border? _dropIndicatorSlot;
    private int? _dropInsertIndex;
    private ItemsControl? _choiceListHitTestSuppressed;

    public void OnHandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control handle
            || handle.DataContext is not ChoiceEditorViewModel choice
            || !e.GetCurrentPoint(handle).Properties.IsLeftButtonPressed)
        {
            return;
        }

        ClearDragCandidate();
        _dragStart = e.GetPosition(handle);
        _dragCandidate = choice;
        _dragPress = e;
        _dragPointer = e.Pointer;
        // Capture so PointerMoved still fires after leaving the small handle before the threshold.
        e.Pointer.Capture(handle);
    }

    public async void OnHandlePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragStart is null
            || _dragCandidate is null
            || _dragPress is null
            || sender is not Control handle)
        {
            return;
        }

        if (!e.GetCurrentPoint(handle).Properties.IsLeftButtonPressed)
        {
            ClearDragCandidate();
            return;
        }

        var delta = e.GetPosition(handle) - _dragStart.Value;
        if (Math.Abs(delta.X) < DragThreshold && Math.Abs(delta.Y) < DragThreshold)
        {
            return;
        }

        var choice = _dragCandidate;
        var press = _dragPress;
        ClearDragCandidate();

        var row = FindChoiceRow(handle);
        if (row is not null)
        {
            row.Classes.Add("dragging");
            _draggingChoiceRow = row;
        }

        _activeDragChoice = choice;
        // Let the drop host receive DragOver/Drop over TextBox/Radio chrome (Avalonia GetTarget).
        SuppressChoiceListHitTesting(handle);
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.Create(ChoiceIdFormat, choice.Id.ToString("N")));
        try
        {
            await DragDrop.DoDragDropAsync(press, transfer, DragDropEffects.Move);
        }
        finally
        {
            EndDrag();
        }
    }

    public void OnHandlePointerReleased(object? sender, PointerReleasedEventArgs e) =>
        ClearDragCandidate();

    public void OnListDragOver(object? sender, DragEventArgs e)
    {
        // Only claim choice reorders — leave file/image drops for question-card handlers.
        if (!IsChoiceDrag(e.DataTransfer) || _activeDragChoice is null)
        {
            return;
        }

        e.Handled = true;

        if (sender is not Border host
            || !host.Classes.Contains("choice-drop-host")
            || host.DataContext is not QuestionEditorViewModel question
            || !ReferenceEquals(question, _activeDragChoice.Question)
            || !TryResolveInsertIndex(host, e.GetPosition(host), question, out var insertIndex))
        {
            e.DragEffects = DragDropEffects.None;
            ClearDropIndicator();
            return;
        }

        e.DragEffects = DragDropEffects.Move;
        // One insert index → one indicator (always "above" that index, or below last).
        ShowDropIndicator(host, question, insertIndex);
    }

    public void OnListDragLeave(object? sender, DragEventArgs e)
    {
        if (!IsChoiceDrag(e.DataTransfer))
        {
            return;
        }

        e.Handled = true;

        if (sender is not Border host || !host.Classes.Contains("choice-drop-host"))
        {
            return;
        }

        var position = e.GetPosition(host);
        if (position.X >= 0
            && position.Y >= 0
            && position.X <= host.Bounds.Width
            && position.Y <= host.Bounds.Height)
        {
            return;
        }

        ClearDropIndicator();
    }

    public void OnListDrop(object? sender, DragEventArgs e)
    {
        if (!IsChoiceDrag(e.DataTransfer) || _activeDragChoice is null)
        {
            return;
        }

        e.Handled = true;

        if (sender is not Border host
            || !host.Classes.Contains("choice-drop-host")
            || host.DataContext is not QuestionEditorViewModel question
            || !ReferenceEquals(question, _activeDragChoice.Question))
        {
            ClearDropIndicator();
            return;
        }

        var insertIndex = _dropInsertIndex
            ?? (TryResolveInsertIndex(host, e.GetPosition(host), question, out var resolved)
                ? resolved
                : -1);
        if (insertIndex >= 0)
        {
            question.MoveChoice(_activeDragChoice, insertIndex);
        }

        ClearDropIndicator();
    }

    public void Reset()
    {
        ClearDragCandidate();
        EndDrag();
    }

    private void ClearDragCandidate()
    {
        _dragPointer?.Capture(null);
        _dragPointer = null;
        _dragStart = null;
        _dragCandidate = null;
        _dragPress = null;
    }

    private void EndDrag()
    {
        _activeDragChoice = null;
        if (_draggingChoiceRow is not null)
        {
            _draggingChoiceRow.Classes.Remove("dragging");
            _draggingChoiceRow = null;
        }

        RestoreChoiceListHitTesting();
        ClearDropIndicator();
    }

    private void SuppressChoiceListHitTesting(Visual origin)
    {
        RestoreChoiceListHitTesting();
        var list = FindChoicesList(origin);
        if (list is null)
        {
            return;
        }

        list.IsHitTestVisible = false;
        _choiceListHitTestSuppressed = list;
    }

    private void RestoreChoiceListHitTesting()
    {
        if (_choiceListHitTestSuppressed is null)
        {
            return;
        }

        _choiceListHitTestSuppressed.IsHitTestVisible = true;
        _choiceListHitTestSuppressed = null;
    }

    private void ShowDropIndicator(Visual origin, QuestionEditorViewModel question, int insertIndex)
    {
        insertIndex = Math.Clamp(insertIndex, 0, question.Choices.Count);
        if (_dropInsertIndex == insertIndex && _dropIndicatorSlot is not null)
        {
            return;
        }

        // Canonical line: above Choices[insertIndex], or below the last choice when appending.
        Border? slot;
        bool below;
        if (insertIndex >= question.Choices.Count)
        {
            slot = FindChoiceSlot(origin, question.Choices[^1]);
            below = true;
        }
        else
        {
            slot = FindChoiceSlot(origin, question.Choices[insertIndex]);
            below = false;
        }

        if (slot is null)
        {
            return;
        }

        SetDropIndicator(slot, below);
        _dropInsertIndex = insertIndex;
    }

    private void SetDropIndicator(Border slot, bool below)
    {
        if (!ReferenceEquals(_dropIndicatorSlot, slot))
        {
            ClearDropIndicatorVisual();
            _dropIndicatorSlot = slot;
        }

        slot.Classes.Set("dropAbove", !below);
        slot.Classes.Set("dropBelow", below);
        ApplyDropIndicatorVisibility(slot, below);
    }

    private void ClearDropIndicator()
    {
        ClearDropIndicatorVisual();
        _dropInsertIndex = null;
    }

    private void ClearDropIndicatorVisual()
    {
        if (_dropIndicatorSlot is null)
        {
            return;
        }

        _dropIndicatorSlot.Classes.Set("dropAbove", false);
        _dropIndicatorSlot.Classes.Set("dropBelow", false);
        ApplyDropIndicatorVisibility(_dropIndicatorSlot, below: null);
        _dropIndicatorSlot = null;
    }

    private static void ApplyDropIndicatorVisibility(Border slot, bool? below)
    {
        if (slot.Child is not Panel content)
        {
            return;
        }

        foreach (var child in content.Children.OfType<Border>())
        {
            if (child.Classes.Contains("above"))
            {
                child.IsVisible = below == false;
            }
            else if (child.Classes.Contains("below"))
            {
                child.IsVisible = below == true;
            }
        }
    }

    private static bool TryResolveInsertIndex(
        Border host,
        Point positionInHost,
        QuestionEditorViewModel question,
        out int insertIndex)
    {
        insertIndex = 0;
        var slots = host.GetVisualDescendants()
            .OfType<Border>()
            .Where(border => border.Classes.Contains("choice-slot"))
            .Select(slot =>
            {
                var origin = slot.TranslatePoint(default, host) ?? default;
                return (
                    Slot: slot,
                    Bounds: new Rect(origin, slot.Bounds.Size),
                    Choice: slot.DataContext as ChoiceEditorViewModel);
            })
            .Where(entry => entry.Choice is not null)
            .OrderBy(entry => entry.Bounds.Y)
            .ToList();

        if (slots.Count == 0)
        {
            return false;
        }

        foreach (var (_, bounds, choice) in slots)
        {
            var index = question.Choices.IndexOf(choice!);
            if (index < 0)
            {
                continue;
            }

            if (positionInHost.Y < bounds.Y)
            {
                insertIndex = index;
                return true;
            }

            if (positionInHost.Y < bounds.Bottom)
            {
                insertIndex = positionInHost.Y >= bounds.Y + bounds.Height / 2
                    ? index + 1
                    : index;
                return true;
            }
        }

        insertIndex = question.Choices.Count;
        return true;
    }

    private static bool IsChoiceDrag(IDataTransfer? data) =>
        data is not null && data.Contains(ChoiceIdFormat);

    private static Border? FindChoiceRow(Visual from) =>
        from.GetVisualAncestors()
            .OfType<Border>()
            .FirstOrDefault(border => border.Classes.Contains("choice-row"));

    private static Border? FindChoiceSlot(Visual origin, ChoiceEditorViewModel choice) =>
        FindChoicesList(origin)?
            .GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border =>
                border.Classes.Contains("choice-slot")
                && ReferenceEquals(border.DataContext, choice));

    private static ItemsControl? FindChoicesList(Visual from)
    {
        if (from is Border host
            && host.Classes.Contains("choice-drop-host")
            && host.Child is ItemsControl hosted
            && hosted.DataContext is QuestionEditorViewModel hostedQuestion
            && ReferenceEquals(hosted.ItemsSource, hostedQuestion.Choices))
        {
            return hosted;
        }

        for (Visual? current = from; current is not null; current = current.GetVisualParent())
        {
            if (current is ItemsControl items
                && items.DataContext is QuestionEditorViewModel question
                && ReferenceEquals(items.ItemsSource, question.Choices))
            {
                return items;
            }
        }

        return null;
    }
}
