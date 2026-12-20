using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

internal sealed class LibraryTreeDragController
{
    private static readonly DropTarget RootTarget = new(null, "Переместить в корень");

    private readonly LibraryTreeView _view;
    private Point? _dragStart;
    private LibraryItemNodeViewModel? _dragItem;
    private PointerPressedEventArgs? _dragPress;
    private string? _activeDragTitle;
    private Guid? _activeDragFolderId;
    private DropTarget? _lastTreeTarget;
    private DataFormat<string>? _itemIdFormat;
    private string? _itemIdFormatKey;

    public LibraryTreeDragController(LibraryTreeView view)
    {
        _view = view;
        AttachDropTarget(_view.LibraryTree, OnCustomTreeDragOver, OnCustomTreeDrop);
        AttachDropTarget(_view.RootDropZone, OnRootZoneDragOver, OnRootZoneDrop);
        AttachDropTarget(_view.CustomRootWhitespaceDropZone, OnRootZoneDragOver, OnRootZoneDrop);
        AttachDropTarget(_view.BuiltInSection, OnBuiltInDragOver, OnBuiltInDrop);
    }

    internal DataFormat<string> ItemIdFormat
    {
        get
        {
            var key = _view.DragFormat;
            if (_itemIdFormat is not null && _itemIdFormatKey == key)
            {
                return _itemIdFormat;
            }

            _itemIdFormatKey = key;
            _itemIdFormat = DataFormat.CreateStringApplicationFormat(key);
            return _itemIdFormat;
        }
    }

    internal bool TryGetDraggedItemId(IDataTransfer? data, out Guid itemId)
    {
        itemId = Guid.Empty;
        var format = ItemIdFormat;
        if (data is null || !data.Contains(format))
        {
            return false;
        }

        var raw = data.TryGetValue(format);
        return Guid.TryParseExact(raw, "N", out itemId) || Guid.TryParse(raw, out itemId);
    }

    public void OnPointerPressed(PointerPressedEventArgs e)
    {
        ClearDragState();
        var point = e.GetCurrentPoint(_view.LibraryTree);
        if (point.Properties.IsRightButtonPressed || !point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (_view.DataContext is LibraryWorkspaceViewModel { ShowsDateGroups: true })
        {
            return;
        }

        var modifiers = e.KeyModifiers;
        if (modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Shift))
        {
            return;
        }

        if (TreeViewInteractionHelper.FindNodeAt<ViewModelBase>(_view.LibraryTree, e.GetPosition(_view.LibraryTree))
            is not LibraryItemNodeViewModel item)
        {
            return;
        }

        _dragStart = e.GetPosition(_view.LibraryTree);
        _dragItem = item;
        _dragPress = e;
    }

    public async void OnPointerMoved(PointerEventArgs e)
    {
        if (_dragStart is null || _dragItem is null || _dragPress is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(_view.LibraryTree).Properties.IsLeftButtonPressed)
        {
            ClearDragState();
            return;
        }

        var delta = e.GetPosition(_view.LibraryTree) - _dragStart.Value;
        if (Math.Abs(delta.X) < 4 && Math.Abs(delta.Y) < 4)
        {
            return;
        }

        if (_view.DataContext is LibraryWorkspaceViewModel { ShowsDateGroups: true })
        {
            ClearDragState();
            return;
        }

        var item = _dragItem;
        var press = _dragPress;
        ClearDragState();
        BeginActiveDrag(item, e.GetPosition(_view.DragOverlayHost));

        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.Create(ItemIdFormat, item.Id.ToString("N")));
        try
        {
            await DragDrop.DoDragDropAsync(press, transfer, DragDropEffects.Move);
        }
        catch (Exception ex)
        {
            if (_view.DataContext is LibraryWorkspaceViewModel workspace)
            {
                workspace.NotifyCaughtError(ex);
            }
        }
        finally
        {
            EndActiveDrag();
        }
    }

    internal void BeginActiveDrag(LibraryItemNodeViewModel item) =>
        BeginActiveDrag(item, new Point(16, 16));

    private void BeginActiveDrag(LibraryItemNodeViewModel item, Point position)
    {
        _activeDragTitle = item.DisplayTitle;
        _activeDragFolderId = item.FolderId;
        _view.RootDropZone.IsVisible = item.FolderId is not null;
        _view.DragTooltipOverlay.Show(
            item.DisplayTitle,
            string.Empty,
            position,
            _view.DragOverlayHost.Bounds.Size,
            forceMeasure: true);
    }

    public void OnPointerReleased() => ClearDragState();

    private void AttachDropTarget(
        Control target,
        EventHandler<DragEventArgs> onDragOver,
        EventHandler<DragEventArgs> onDrop)
    {
        target.AddHandler(DragDrop.DragEnterEvent, onDragOver);
        target.AddHandler(DragDrop.DragOverEvent, onDragOver);
        target.AddHandler(DragDrop.DragLeaveEvent, OnDropTargetDragLeave);
        target.AddHandler(DragDrop.DropEvent, onDrop);
    }

    private void OnCustomTreeDragOver(object? sender, DragEventArgs e)
    {
        if (!TryAcceptDrag(e))
        {
            return;
        }

        ShowTargetPreview(e, ResolveCustomTreeTarget(e));
    }

    private void OnRootZoneDragOver(object? sender, DragEventArgs e)
    {
        if (!TryAcceptDrag(e))
        {
            return;
        }

        ShowTargetPreview(e, RootTarget);
    }

    private void OnBuiltInDragOver(object? sender, DragEventArgs e)
    {
        if (!TryAcceptDrag(e) || _activeDragTitle is null)
        {
            return;
        }

        _view.DragTooltipOverlay.Show(
            _activeDragTitle,
            "Нельзя переместить во встроенные",
            e.GetPosition(_view.DragOverlayHost),
            _view.DragOverlayHost.Bounds.Size);
        e.DragEffects = DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDropTargetDragLeave(object? sender, DragEventArgs e)
    {
        // AllowDrop inherits, so row children are the actual drag targets.
        // Ignore bubbled leave while the pointer is still inside this surface
        // so 2px TreeViewItem gaps keep the last resolved folder.
        if (sender is Visual target && IsPointerInside(target, e))
        {
            return;
        }

        _lastTreeTarget = null;
        _view.DragTooltipOverlay.Hide();
    }

    private static bool IsPointerInside(Visual target, DragEventArgs e)
    {
        var point = e.GetPosition(target);
        return point.X >= 0
               && point.Y >= 0
               && point.X <= target.Bounds.Width
               && point.Y <= target.Bounds.Height;
    }

    private async void OnCustomTreeDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        await DropOnTargetAsync(e, ResolveCustomTreeTarget(e));
    }

    private async void OnRootZoneDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        await DropOnTargetAsync(e, RootTarget);
    }

    private void OnBuiltInDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        _view.DragTooltipOverlay.Hide();
    }

    private bool TryAcceptDrag(DragEventArgs e)
    {
        if (_view.DataContext is LibraryWorkspaceViewModel { ShowsDateGroups: true }
            || !TryGetDraggedItemId(e.DataTransfer, out _)
            || _activeDragTitle is null)
        {
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
            _view.DragTooltipOverlay.Hide();
            return false;
        }

        return true;
    }

    private void ShowTargetPreview(DragEventArgs e, DropTarget? target)
    {
        e.Handled = true;
        if (target is not { } resolved || _activeDragTitle is null)
        {
            e.DragEffects = DragDropEffects.None;
            _view.DragTooltipOverlay.Hide();
            return;
        }

        var allowed = resolved.FolderId != _activeDragFolderId;
        _view.DragTooltipOverlay.Show(
            _activeDragTitle,
            allowed ? resolved.DestinationLabel : "Уже в этой папке",
            e.GetPosition(_view.DragOverlayHost),
            _view.DragOverlayHost.Bounds.Size);
        e.DragEffects = allowed ? DragDropEffects.Move : DragDropEffects.None;
    }

    private async Task DropOnTargetAsync(DragEventArgs e, DropTarget? target)
    {
        if (target is not { } resolved
            || resolved.FolderId == _activeDragFolderId
            || !TryGetDropWorkspace(e, out var workspace, out var itemId))
        {
            _view.DragTooltipOverlay.Hide();
            return;
        }

        try
        {
            await workspace.MoveItemByDragAsync(itemId, resolved.FolderId);
        }
        catch (Exception ex)
        {
            workspace.NotifyCaughtError(ex);
        }
    }

    private bool TryGetDropWorkspace(
        DragEventArgs e,
        out LibraryWorkspaceViewModel workspace,
        out Guid itemId)
    {
        workspace = null!;
        itemId = Guid.Empty;
        if (_view.DataContext is not LibraryWorkspaceViewModel current
            || current.ShowsDateGroups
            || !TryGetDraggedItemId(e.DataTransfer, out itemId))
        {
            return false;
        }

        workspace = current;
        return true;
    }

    private DropTarget? ResolveCustomTreeTarget(DragEventArgs e)
    {
        DropTarget? resolved = TreeViewInteractionHelper.FindNodeAt<ViewModelBase>(
            _view.LibraryTree, e.GetPosition(_view.LibraryTree)) switch
        {
            LibraryFolderNodeViewModel folder => new DropTarget(
                folder.Id,
                $"Переместить в «{folder.Name}»"),
            LibraryItemNodeViewModel item => new DropTarget(
                item.FolderId,
                FormatFolderDestination(item.FolderId)),
            _ => null
        };

        if (resolved is { } target)
        {
            _lastTreeTarget = target;
            return target;
        }

        // Preserve target across 2px vertical margins between TreeViewItems;
        // cleared immediately on DragLeave so it never leaks outside LibraryTree.
        return _lastTreeTarget;
    }

    private string FormatFolderDestination(Guid? folderId)
    {
        if (folderId is null)
        {
            return "Переместить в корень";
        }

        return _view.DataContext is LibraryWorkspaceViewModel workspace
            && workspace.FindFolderNode(folderId.Value) is { } folder
            ? $"Переместить в «{folder.Name}»"
            : "Переместить в папку";
    }

    private void EndActiveDrag()
    {
        _activeDragTitle = null;
        _activeDragFolderId = null;
        _lastTreeTarget = null;
        _view.RootDropZone.IsVisible = false;
        _view.DragTooltipOverlay.Hide();
    }

    private void ClearDragState()
    {
        _dragStart = null;
        _dragItem = null;
        _dragPress = null;
    }

    private readonly record struct DropTarget(Guid? FolderId, string DestinationLabel);
}
