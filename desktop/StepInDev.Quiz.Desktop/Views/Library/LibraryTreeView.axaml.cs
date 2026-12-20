using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class LibraryTreeView : UserControl
{
    public static readonly StyledProperty<object?> ToolbarProperty =
        AvaloniaProperty.Register<LibraryTreeView, object?>(nameof(Toolbar));

    public static readonly StyledProperty<object?> HeaderContentProperty =
        AvaloniaProperty.Register<LibraryTreeView, object?>(nameof(HeaderContent));

    public static readonly StyledProperty<ContextMenu?> TreeContextMenuProperty =
        AvaloniaProperty.Register<LibraryTreeView, ContextMenu?>(nameof(TreeContextMenu));

    public static readonly StyledProperty<ContextMenu?> BuiltInContextMenuProperty =
        AvaloniaProperty.Register<LibraryTreeView, ContextMenu?>(nameof(BuiltInContextMenu));

    public static readonly StyledProperty<ICommand?> CreateItemCommandProperty =
        AvaloniaProperty.Register<LibraryTreeView, ICommand?>(nameof(CreateItemCommand));

    public static readonly StyledProperty<Geometry?> ItemIconProperty =
        AvaloniaProperty.Register<LibraryTreeView, Geometry?>(nameof(ItemIcon));

    public static readonly StyledProperty<string> DragFormatProperty =
        AvaloniaProperty.Register<LibraryTreeView, string>(nameof(DragFormat), "x-stepindev-library-id");

    private readonly LibraryTreeDragController _drag;
    private DataFormat<string>? _itemIdFormat;
    private string? _itemIdFormatKey;
    private LibraryWorkspaceViewModel? _workspace;

    public LibraryTreeView()
    {
        InitializeComponent();
        _drag = new LibraryTreeDragController(this);
        LibraryTree.SelectionMode = SelectionMode.Multiple;
        LibraryTree.SelectionChanged += OnTreeSelectionChanged;
        LibraryTree.AddHandler(InputElement.PointerPressedEvent, OnTreePointerPressed, handledEventsToo: true);
        LibraryTree.AddHandler(InputElement.PointerMovedEvent, OnTreePointerMoved, handledEventsToo: true);
        LibraryTree.AddHandler(InputElement.PointerReleasedEvent, OnTreePointerReleased, handledEventsToo: true);
        LibraryTree.AddHandler(InputElement.DoubleTappedEvent, OnTreeDoubleTapped);
        BuiltInTree.SelectionChanged += OnBuiltInTreeSelectionChanged;
        BuiltInTree.AddHandler(InputElement.PointerPressedEvent, OnBuiltInTreePointerPressed, handledEventsToo: true);
        BuiltInTree.AddHandler(InputElement.DoubleTappedEvent, OnBuiltInTreeDoubleTapped);
        DropHost.AddHandler(DragDrop.DragEnterEvent, OnTreeDragOver);
        DropHost.AddHandler(DragDrop.DragOverEvent, OnTreeDragOver);
        DropHost.AddHandler(DragDrop.DropEvent, OnTreeDrop);
        SearchBox.KeyDown += OnSearchBoxKeyDown;
        DataContextChanged += OnDataContextChanged;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        SyncWorkspaceSubscription();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnsubscribeWorkspace();
        base.OnDetachedFromVisualTree(e);
    }

    internal TreeView LibraryTreeControl => LibraryTree;

    internal Border RootDropZoneControl => RootDropZone;

    internal Panel DragOverlayHostControl => DragOverlayHost;

    internal Controls.DragTooltipOverlay DragTooltipOverlayControl => DragTooltipOverlay;

    internal TreeView BuiltInTreeControl => BuiltInTree;

    internal Border SectionDividerControl => SectionDivider;

    internal StackPanel BuiltInSectionControl => BuiltInSection;

    internal Control HeaderChromeControl => HeaderChrome;

    internal Control SearchChromeControl => SearchChrome;

    internal Control CustomSectionHeaderControl => CustomSectionHeader;

    internal void BeginActiveDrag(LibraryItemNodeViewModel item) => _drag.BeginActiveDrag(item);

    internal DataFormat<string> ItemIdFormat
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

    public object? Toolbar
    {
        get => GetValue(ToolbarProperty);
        set => SetValue(ToolbarProperty, value);
    }

    public object? HeaderContent
    {
        get => GetValue(HeaderContentProperty);
        set => SetValue(HeaderContentProperty, value);
    }

    public ContextMenu? TreeContextMenu
    {
        get => GetValue(TreeContextMenuProperty);
        set => SetValue(TreeContextMenuProperty, value);
    }

    public ContextMenu? BuiltInContextMenu
    {
        get => GetValue(BuiltInContextMenuProperty);
        set => SetValue(BuiltInContextMenuProperty, value);
    }

    public ICommand? CreateItemCommand
    {
        get => GetValue(CreateItemCommandProperty);
        set => SetValue(CreateItemCommandProperty, value);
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

    private void OnSearchBoxKeyDown(object? sender, KeyEventArgs e) =>
        TreeViewInteractionHelper.HandleSearchEscape(
            e,
            () => DataContext is LibraryWorkspaceViewModel { HasSearchText: true },
            () =>
            {
                if (DataContext is LibraryWorkspaceViewModel workspace)
                {
                    workspace.SearchText = string.Empty;
                }
            });

    private void OnDataContextChanged(object? sender, EventArgs e) => SyncWorkspaceSubscription();

    private void SyncWorkspaceSubscription()
    {
        UnsubscribeWorkspace();
        if (VisualRoot is null)
        {
            return;
        }

        _workspace = DataContext as LibraryWorkspaceViewModel;
        if (_workspace is not null)
        {
            _workspace.PropertyChanged += OnWorkspacePropertyChanged;
        }
    }

    private void UnsubscribeWorkspace()
    {
        if (_workspace is null)
        {
            return;
        }

        _workspace.PropertyChanged -= OnWorkspacePropertyChanged;
        _workspace = null;
    }

    private void OnWorkspacePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LibraryWorkspaceViewModel.SelectedBuiltInNode)
            && _workspace?.SelectedBuiltInNode is { } builtIn)
        {
            Dispatcher.UIThread.Post(() => RevealBuiltInRow(builtIn), DispatcherPriority.Loaded);
            return;
        }

        if (e.PropertyName != nameof(LibraryWorkspaceViewModel.SelectedNode) || _workspace?.SelectedNode is not null)
        {
            return;
        }

        if (LibraryTree.SelectedItems.Count > 0)
        {
            LibraryTree.SelectedItems.Clear();
        }
    }

    private void RevealBuiltInRow(LibraryBuiltInItemNodeViewModel node)
    {
        if (VisualRoot is null)
        {
            return;
        }

        var row = BuiltInTree.GetVisualDescendants()
            .OfType<TreeViewItem>()
            .FirstOrDefault(item => ReferenceEquals(item.DataContext, node));
        row?.BringIntoView();
    }

    private void OnTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not LibraryWorkspaceViewModel workspace)
        {
            return;
        }

        workspace.SetSelectedNodes(LibraryTree.SelectedItems.OfType<ViewModelBase>().ToList());
    }

    private void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(LibraryTree);
        if (point.Properties.IsRightButtonPressed)
        {
            EnsureContextMenuSelection(e.GetPosition(LibraryTree));
            return;
        }

        _drag.OnPointerPressed(e);
    }

    private void EnsureContextMenuSelection(Point position)
    {
        if (TreeViewInteractionHelper.FindNodeAt<ViewModelBase>(LibraryTree, position) is not { } node)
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

    private void OnTreePointerMoved(object? sender, PointerEventArgs e) => _drag.OnPointerMoved(e);

    private void OnTreePointerReleased(object? sender, PointerReleasedEventArgs e) => _drag.OnPointerReleased();

    private static void OnTreeDoubleTapped(object? sender, TappedEventArgs e) =>
        TreeViewInteractionHelper.TryToggleOnDoubleTap(
            e,
            node => node is ILibraryGroupNode { Items.Count: > 0 });

    private void OnTreeDragOver(object? sender, DragEventArgs e) => _drag.OnDragOver(e);

    private void OnTreeDrop(object? sender, DragEventArgs e) => _drag.OnDrop(e);

    private void OnBuiltInTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not LibraryWorkspaceViewModel workspace || !BuiltInTree.IsVisible)
        {
            return;
        }

        if (BuiltInTree.SelectedItem is LibraryBuiltInItemNodeViewModel item)
        {
            _ = workspace.SelectBuiltInNodeAsync(item);
            return;
        }

        if (BuiltInTree.SelectedItem is LibraryBuiltInGroupNodeViewModel)
        {
            BuiltInTree.SelectedItem = workspace.SelectedBuiltInNode;
        }
    }

    private static void OnBuiltInTreeDoubleTapped(object? sender, TappedEventArgs e) =>
        TreeViewInteractionHelper.TryToggleOnDoubleTap(
            e,
            node => node is LibraryBuiltInGroupNodeViewModel { HasChildren: true });

    private void OnBuiltInTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not LibraryWorkspaceViewModel workspace
            || !e.GetCurrentPoint(BuiltInTree).Properties.IsRightButtonPressed)
        {
            return;
        }

        if (TreeViewInteractionHelper.FindNodeAt<ViewModelBase>(BuiltInTree, e.GetPosition(BuiltInTree))
            is LibraryBuiltInItemNodeViewModel item)
        {
            if (!ReferenceEquals(BuiltInTree.SelectedItem, item))
            {
                BuiltInTree.SelectedItem = item;
                return;
            }

            _ = workspace.SelectBuiltInNodeAsync(item);
        }
    }
}
