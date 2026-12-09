using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class LibraryTreeView : UserControl
{
    public static readonly StyledProperty<object?> ToolbarProperty =
        AvaloniaProperty.Register<LibraryTreeView, object?>(nameof(Toolbar));

    public static readonly StyledProperty<ContextMenu?> TreeContextMenuProperty =
        AvaloniaProperty.Register<LibraryTreeView, ContextMenu?>(nameof(TreeContextMenu));

    public static readonly StyledProperty<Geometry?> ItemIconProperty =
        AvaloniaProperty.Register<LibraryTreeView, Geometry?>(nameof(ItemIcon));

    public static readonly StyledProperty<string> DragFormatProperty =
        AvaloniaProperty.Register<LibraryTreeView, string>(nameof(DragFormat), "x-stepindev-library-id");

    private static readonly Vector TooltipOffset = new(16, 12);

    private DataFormat<string>? _itemIdFormat;
    private string? _itemIdFormatKey;
    private Point? _dragStart;
    private LibraryItemNodeViewModel? _dragItem;
    private PointerPressedEventArgs? _dragPress;
    private string? _activeDragTitle;
    private Guid? _activeDragFolderId;
    private DropTarget? _lastDropTarget;
    private Size _dragTooltipSize;

    public LibraryTreeView()
    {
        InitializeComponent();
        LibraryTree.SelectionMode = SelectionMode.Multiple;
        LibraryTree.SelectionChanged += OnTreeSelectionChanged;
        LibraryTree.AddHandler(InputElement.PointerPressedEvent, OnTreePointerPressed, handledEventsToo: true);
        LibraryTree.AddHandler(InputElement.PointerMovedEvent, OnTreePointerMoved, handledEventsToo: true);
        LibraryTree.AddHandler(InputElement.PointerReleasedEvent, OnTreePointerReleased, handledEventsToo: true);
        LibraryTree.AddHandler(InputElement.DoubleTappedEvent, OnTreeDoubleTapped);
        // Gaps between items hit this host, not a TreeViewItem; handle enter too (target changes).
        DropHost.AddHandler(DragDrop.DragEnterEvent, OnTreeDragOver);
        DropHost.AddHandler(DragDrop.DragOverEvent, OnTreeDragOver);
        DropHost.AddHandler(DragDrop.DropEvent, OnTreeDrop);
        SearchBox.KeyDown += OnSearchBoxKeyDown;
    }

    private void OnSearchBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is LibraryWorkspaceViewModel { HasSearchText: true } workspace)
        {
            workspace.SearchText = string.Empty;
            e.Handled = true;
        }
    }

    public object? Toolbar
    {
        get => GetValue(ToolbarProperty);
        set => SetValue(ToolbarProperty, value);
    }

    public ContextMenu? TreeContextMenu
    {
        get => GetValue(TreeContextMenuProperty);
        set => SetValue(TreeContextMenuProperty, value);
    }

    public Geometry? ItemIcon
    {
        get => GetValue(ItemIconProperty);
        set => SetValue(ItemIconProperty, value);
    }

    public string DragFormat
    {
        get => GetValue(DragFormatProperty);
        set => SetValue(DragFormatProperty, value);
    }

    private DataFormat<string> ItemIdFormat
    {
        get
        {
            var key = DragFormat;
            if (_itemIdFormat is not null && _itemIdFormatKey == key)
            {
                return _itemIdFormat;
            }

            _itemIdFormatKey = key;
            _itemIdFormat = DataFormat.CreateStringApplicationFormat(key);
            return _itemIdFormat;
        }
    }

    private void OnTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not LibraryWorkspaceViewModel workspace)
        {
            return;
        }

        var selected = LibraryTree.SelectedItems
            .OfType<ViewModelBase>()
            .ToList();
        workspace.SetSelectedNodes(selected);
    }

    private void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        ClearDragState();

        var point = e.GetCurrentPoint(LibraryTree);
        if (point.Properties.IsRightButtonPressed)
        {
            EnsureContextMenuSelection(e.GetPosition(LibraryTree));
            return;
        }

        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (DataContext is LibraryWorkspaceViewModel { ShowsDateGroups: true })
        {
            return;
        }

        var modifiers = e.KeyModifiers;
        if (modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Shift))
        {
            return;
        }

        if (FindNodeAt(e.GetPosition(LibraryTree)) is not LibraryItemNodeViewModel item)
        {
            return;
        }

        _dragStart = e.GetPosition(LibraryTree);
        _dragItem = item;
        _dragPress = e;
    }

    private void EnsureContextMenuSelection(Point position)
    {
        if (FindNodeAt(position) is not ViewModelBase node)
        {
            return;
        }

        if (LibraryTree.SelectedItems.OfType<ViewModelBase>().Contains(node))
        {
            return;
        }

        LibraryTree.SelectedItems.Clear();
        LibraryTree.SelectedItem = node;
    }

    private async void OnTreePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragStart is null || _dragItem is null || _dragPress is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(LibraryTree).Properties.IsLeftButtonPressed)
        {
            ClearDragState();
            return;
        }

        var delta = e.GetPosition(LibraryTree) - _dragStart.Value;
        if (Math.Abs(delta.X) < 4 && Math.Abs(delta.Y) < 4)
        {
            return;
        }

        if (DataContext is LibraryWorkspaceViewModel { ShowsDateGroups: true })
        {
            ClearDragState();
            return;
        }

        var item = _dragItem;
        var press = _dragPress;
        ClearDragState();

        _activeDragTitle = item.DisplayTitle;
        _activeDragFolderId = item.FolderId;
        RootDropZone.IsVisible = item.FolderId is not null;
        UpdateDragTooltip(item.DisplayTitle, string.Empty, forceMeasure: true);
        PositionDragTooltip(e.GetPosition(DragOverlayHost));

        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.Create(ItemIdFormat, item.Id.ToString("N")));
        try
        {
            await DragDrop.DoDragDropAsync(press, transfer, DragDropEffects.Move);
        }
        finally
        {
            EndActiveDrag();
        }
    }

    private void OnTreePointerReleased(object? sender, PointerReleasedEventArgs e) => ClearDragState();

    private static void OnTreeDoubleTapped(object? sender, TappedEventArgs e)
    {
        // Avalonia only toggles on PART_HeaderPresenter. Double-tap on the rest of the
        // selected row (padding, chevron column) still selects, but would not expand.
        if (FindOwningTreeViewItem(e.Source) is not TreeViewItem item
            || item.DataContext is not ILibraryGroupNode group
            || group.Items.Count == 0
            || IsExpandCollapseChevron(e.Source))
        {
            return;
        }

        group.IsExpanded = !group.IsExpanded;
        e.Handled = true;
    }

    private static TreeViewItem? FindOwningTreeViewItem(object? source)
    {
        for (var visual = source as Visual; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is TreeViewItem item)
            {
                return item;
            }
        }

        return null;
    }

    private static bool IsExpandCollapseChevron(object? source)
    {
        for (var visual = source as Visual;
             visual is not null && visual is not TreeViewItem;
             visual = visual.GetVisualParent())
        {
            if (visual is ToggleButton { Name: "PART_ExpandCollapseChevron" })
            {
                return true;
            }
        }

        return false;
    }

    private void ClearDragState()
    {
        _dragStart = null;
        _dragItem = null;
        _dragPress = null;
    }

    private void OnTreeDragOver(object? sender, DragEventArgs e)
    {
        if (DataContext is LibraryWorkspaceViewModel { ShowsDateGroups: true }
            || !TryGetDraggedItemId(e.DataTransfer, out _)
            || _activeDragTitle is null)
        {
            e.DragEffects = DragDropEffects.None;
            e.Handled = true;
            HideDragTooltip();
            return;
        }

        var target = ResolveDropTarget(e);
        var allowed = target.FolderId != _activeDragFolderId;
        var subtitle = allowed
            ? target.DestinationLabel
            : "Уже в этой папке";

        UpdateDragTooltip(_activeDragTitle, subtitle);
        PositionDragTooltip(e.GetPosition(DragOverlayHost));

        e.DragEffects = allowed ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnTreeDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;

        if (DataContext is LibraryWorkspaceViewModel { ShowsDateGroups: true }
            || !TryGetDraggedItemId(e.DataTransfer, out var itemId)
            || DataContext is not LibraryWorkspaceViewModel workspace)
        {
            HideDragTooltip();
            return;
        }

        var target = ResolveDropTarget(e);
        await workspace.MoveItemByDragAsync(itemId, target.FolderId);
    }

    private DropTarget ResolveDropTarget(DragEventArgs e)
    {
        if (RootDropZone.IsVisible && IsDragOver(RootDropZone, e))
        {
            var root = new DropTarget(null, "Переместить в корень");
            _lastDropTarget = root;
            return root;
        }

        DropTarget? resolved = FindNodeAt(e.GetPosition(LibraryTree)) switch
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

    private static bool IsDragOver(Visual visual, DragEventArgs e)
    {
        var point = e.GetPosition(visual);
        return point.X >= 0
               && point.Y >= 0
               && point.X <= visual.Bounds.Width
               && point.Y <= visual.Bounds.Height;
    }

    private string FormatFolderDestination(Guid? folderId)
    {
        if (folderId is null)
        {
            return "Переместить в корень";
        }

        if (DataContext is LibraryWorkspaceViewModel workspace)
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

    private ViewModelBase? FindNodeAt(Point position)
    {
        var hit = LibraryTree.InputHitTest(position);
        for (var visual = hit as Visual; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is TreeViewItem { DataContext: ViewModelBase node })
            {
                return node;
            }
        }

        return null;
    }

    private void UpdateDragTooltip(string title, string subtitle, bool forceMeasure = false)
    {
        var textChanged = DragTooltipTitle.Text != title || DragTooltipSubtitle.Text != subtitle;
        if (textChanged)
        {
            DragTooltipTitle.Text = title;
            DragTooltipSubtitle.Text = subtitle;
        }

        var shouldMeasure = forceMeasure;
        if (!DragTooltip.IsVisible)
        {
            DragTooltip.IsVisible = true;
            shouldMeasure = true;
        }

        if (shouldMeasure || textChanged)
        {
            DragTooltip.Measure(Size.Infinity);
            DragTooltip.Arrange(new Rect(DragTooltip.DesiredSize));
            _dragTooltipSize = DragTooltip.DesiredSize;
        }
    }

    private void HideDragTooltip()
    {
        DragTooltip.IsVisible = false;
        _dragTooltipSize = default;
    }

    private void EndActiveDrag()
    {
        _activeDragTitle = null;
        _activeDragFolderId = null;
        _lastDropTarget = null;
        RootDropZone.IsVisible = false;
        HideDragTooltip();
    }

    private void PositionDragTooltip(Point pointerInHost)
    {
        var transform = (TranslateTransform)DragTooltip.RenderTransform!;
        var x = pointerInHost.X + TooltipOffset.X;
        var y = pointerInHost.Y + TooltipOffset.Y;

        var size = _dragTooltipSize;
        if (size == default && DragTooltip.Bounds is { Width: > 0, Height: > 0 } bounds)
        {
            size = bounds.Size;
        }

        var hostWidth = DragOverlayHost.Bounds.Width;
        var hostHeight = DragOverlayHost.Bounds.Height;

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

    private bool TryGetDraggedItemId(IDataTransfer? data, out Guid itemId)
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

    private readonly record struct DropTarget(Guid? FolderId, string DestinationLabel);
}
