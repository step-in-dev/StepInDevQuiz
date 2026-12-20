using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.Controls;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

internal sealed class LibraryTreeDragController
{
    private readonly LibraryTreeView _view;
    private Point? _dragStart;
    private LibraryItemNodeViewModel? _dragItem;
    private PointerPressedEventArgs? _dragPress;
    private string? _activeDragTitle;
    private Guid? _activeDragFolderId;
    private DropTarget? _lastDropTarget;
    private DataFormat<string>? _itemIdFormat;
    private string? _itemIdFormatKey;

    public LibraryTreeDragController(LibraryTreeView view) => _view = view;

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

    public void OnDragOver(DragEventArgs e)
    {
        if (_view.DataContext is LibraryWorkspaceViewModel { ShowsDateGroups: true }
            || !TryGetDraggedItemId(e.DataTransfer, out _)
            || _activeDragTitle is null)
        {
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
            _view.DragTooltipOverlay.Hide();
            return;
        }

        if (RejectedDropReason(e) is { } reason)
        {
            _view.DragTooltipOverlay.Show(
                _activeDragTitle,
                reason,
                e.GetPosition(_view.DragOverlayHost),
                _view.DragOverlayHost.Bounds.Size);
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        var target = ResolveDropTarget(e);
        var allowed = target.FolderId != _activeDragFolderId;
        _view.DragTooltipOverlay.Show(
            _activeDragTitle,
            allowed ? target.DestinationLabel : "Уже в этой папке",
            e.GetPosition(_view.DragOverlayHost),
            _view.DragOverlayHost.Bounds.Size);
        e.DragEffects = allowed ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    public async void OnDrop(DragEventArgs e)
    {
        e.Handled = true;
        if (_activeDragTitle is null
            || !TryGetDropWorkspace(e, out var workspace, out var itemId))
        {
            _view.DragTooltipOverlay.Hide();
            return;
        }

        try
        {
            var target = ResolveDropTarget(e);
            if (target.FolderId == _activeDragFolderId)
            {
                _view.DragTooltipOverlay.Hide();
                return;
            }

            await workspace.MoveItemByDragAsync(itemId, target.FolderId);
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

        if (RejectedDropReason(e) is not null)
        {
            return false;
        }

        workspace = current;
        return true;
    }

    public void OnDragLeave(DragEventArgs e)
    {
        if (!IsDragOver(_view.DropHost, e))
        {
            _view.DragTooltipOverlay.Hide();
        }
    }

    private string? RejectedDropReason(DragEventArgs e)
    {
        if (IsOverRootDropZone(e))
        {
            return null;
        }

        if (IsOverBuiltInSection(e))
        {
            return "Нельзя переместить во встроенные";
        }

        return IsOverLibraryChrome(e) ? "Нельзя переместить сюда" : null;
    }

    private bool IsOverRootDropZone(DragEventArgs e) =>
        _view.RootDropZone.IsVisible && IsDragOver(_view.RootDropZone, e);

    private bool IsOverBuiltInSection(DragEventArgs e)
    {
        if (_view.DataContext is not LibraryWorkspaceViewModel { ShowBuiltInSection: true }
            || !_view.DropHost.IsVisible
            || !IsDragOver(_view.DropHost, e))
        {
            return false;
        }

        if (_view.SectionDivider.IsVisible && IsDragOver(_view.SectionDivider, e, inflate: 4))
        {
            return true;
        }

        // Inflate covers DropHost padding beside the built-in section.
        return _view.BuiltInSection.IsVisible && IsDragOver(_view.BuiltInSection, e, inflate: 4);
    }

    private bool IsOverLibraryChrome(DragEventArgs e)
    {
        if (_view.HeaderChrome.IsVisible && IsDragOver(_view.HeaderChrome, e))
        {
            return true;
        }

        if (IsDragOver(_view.SearchChrome, e))
        {
            return true;
        }

        return _view.CustomSection.IsVisible
            && IsDragOver(_view.CustomSectionHeader, e);
    }

    private DropTarget ResolveDropTarget(DragEventArgs e)
    {
        if (IsOverRootDropZone(e))
        {
            var root = new DropTarget(null, "Переместить в корень");
            _lastDropTarget = root;
            return root;
        }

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
            _lastDropTarget = target;
            return target;
        }

        if (IsDragOver(_view.LibraryTree, e) && _lastDropTarget is { } last)
        {
            return last;
        }

        return new DropTarget(null, "Переместить в корень");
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
        _lastDropTarget = null;
        _view.RootDropZone.IsVisible = false;
        _view.DragTooltipOverlay.Hide();
    }

    private void ClearDragState()
    {
        _dragStart = null;
        _dragItem = null;
        _dragPress = null;
    }

    private static bool IsDragOver(Visual visual, DragEventArgs e, double inflate = 0)
    {
        var point = e.GetPosition(visual);
        return point.X >= -inflate
               && point.Y >= -inflate
               && point.X <= visual.Bounds.Width + inflate
               && point.Y <= visual.Bounds.Height + inflate;
    }

    private readonly record struct DropTarget(Guid? FolderId, string DestinationLabel);
}
