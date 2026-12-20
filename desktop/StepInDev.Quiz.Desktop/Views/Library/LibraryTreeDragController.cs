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

    public LibraryTreeDragController(LibraryTreeView view) => _view = view;

    public void OnPointerPressed(PointerPressedEventArgs e)
    {
        ClearDragState();
        var point = e.GetCurrentPoint(_view.LibraryTreeControl);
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

        if (TreeViewInteractionHelper.FindNodeAt<ViewModelBase>(_view.LibraryTreeControl, e.GetPosition(_view.LibraryTreeControl))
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

        if (!e.GetCurrentPoint(_view.LibraryTreeControl).Properties.IsLeftButtonPressed)
        {
            ClearDragState();
            return;
        }

        var delta = e.GetPosition(_view.LibraryTreeControl) - _dragStart.Value;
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

        _activeDragTitle = item.DisplayTitle;
        _activeDragFolderId = item.FolderId;
        _view.RootDropZoneControl.IsVisible = item.FolderId is not null;
        _view.DragTooltipOverlayControl.Show(
            item.DisplayTitle, string.Empty, e.GetPosition(_view.DragOverlayHostControl), _view.DragOverlayHostControl.Bounds.Size, forceMeasure: true);

        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.Create(_view.ItemIdFormat, item.Id.ToString("N")));
        try
        {
            await DragDrop.DoDragDropAsync(press, transfer, DragDropEffects.Move);
        }
        finally
        {
            EndActiveDrag();
        }
    }

    internal void BeginActiveDrag(LibraryItemNodeViewModel item)
    {
        _activeDragTitle = item.DisplayTitle;
        _activeDragFolderId = item.FolderId;
        _view.RootDropZoneControl.IsVisible = item.FolderId is not null;
        _view.DragTooltipOverlayControl.Show(
            item.DisplayTitle,
            string.Empty,
            new Point(16, 16),
            _view.DragOverlayHostControl.Bounds.Size,
            forceMeasure: true);
    }

    public void OnPointerReleased() => ClearDragState();

    public void OnDragOver(DragEventArgs e)
    {
        if (_view.DataContext is LibraryWorkspaceViewModel { ShowsDateGroups: true }
            || !_view.TryGetDraggedItemId(e.DataTransfer, out _)
            || _activeDragTitle is null)
        {
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
            _view.DragTooltipOverlayControl.Hide();
            return;
        }

        if (IsOverBuiltInSection(e) || IsOverLibraryChrome(e))
        {
            _view.DragTooltipOverlayControl.Show(
                _activeDragTitle,
                IsOverBuiltInSection(e) ? "Нельзя переместить во встроенные" : "Нельзя переместить сюда",
                e.GetPosition(_view.DragOverlayHostControl),
                _view.DragOverlayHostControl.Bounds.Size);
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        var target = ResolveDropTarget(e);
        var allowed = target.FolderId != _activeDragFolderId;
        _view.DragTooltipOverlayControl.Show(
            _activeDragTitle,
            allowed ? target.DestinationLabel : "Уже в этой папке",
            e.GetPosition(_view.DragOverlayHostControl),
            _view.DragOverlayHostControl.Bounds.Size);
        e.DragEffects = allowed ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    public async void OnDrop(DragEventArgs e)
    {
        e.Handled = true;
        if (!TryGetDropWorkspace(e, out var workspace, out var itemId))
        {
            _view.DragTooltipOverlayControl.Hide();
            return;
        }

        var target = ResolveDropTarget(e);
        await workspace.MoveItemByDragAsync(itemId, target.FolderId);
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
            || !_view.TryGetDraggedItemId(e.DataTransfer, out itemId))
        {
            return false;
        }

        if (IsOverBuiltInSection(e) || IsOverLibraryChrome(e))
        {
            return false;
        }

        workspace = current;
        return true;
    }

    private bool IsOverBuiltInSection(DragEventArgs e)
    {
        if (_view.DataContext is not LibraryWorkspaceViewModel { ShowBuiltInSection: true })
        {
            return false;
        }

        if (_view.SectionDividerControl.IsVisible && IsDragOver(_view.SectionDividerControl, e, inflate: 4))
        {
            return true;
        }

        return _view.BuiltInSectionControl.IsVisible && IsDragOver(_view.BuiltInSectionControl, e);
    }

    private bool IsOverLibraryChrome(DragEventArgs e)
    {
        if (_view.HeaderChromeControl.IsVisible && IsDragOver(_view.HeaderChromeControl, e))
        {
            return true;
        }

        if (IsDragOver(_view.SearchChromeControl, e))
        {
            return true;
        }

        return _view.CustomSectionHeaderControl.IsVisible
            && IsDragOver(_view.CustomSectionHeaderControl, e);
    }

    private DropTarget ResolveDropTarget(DragEventArgs e)
    {
        if (_view.RootDropZoneControl.IsVisible && IsDragOver(_view.RootDropZoneControl, e))
        {
            var root = new DropTarget(null, "Переместить в корень");
            _lastDropTarget = root;
            return root;
        }

        DropTarget? resolved = TreeViewInteractionHelper.FindNodeAt<ViewModelBase>(
            _view.LibraryTreeControl, e.GetPosition(_view.LibraryTreeControl)) switch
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

        return _lastDropTarget ?? new DropTarget(null, "Переместить в корень");
    }

    private string FormatFolderDestination(Guid? folderId)
    {
        if (folderId is null)
        {
            return "Переместить в корень";
        }

        if (_view.DataContext is LibraryWorkspaceViewModel workspace)
        {
            foreach (var node in workspace.TreeRoots)
            {
                if (node is LibraryFolderNodeViewModel folder && folder.Id == folderId)
                {
                    return $"Переместить в «{folder.Name}»";
                }
            }
        }

        return "Переместить в папку";
    }

    private void EndActiveDrag()
    {
        _activeDragTitle = null;
        _activeDragFolderId = null;
        _lastDropTarget = null;
        _view.RootDropZoneControl.IsVisible = false;
        _view.DragTooltipOverlayControl.Hide();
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
