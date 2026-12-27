using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class LibraryTreeView : UserControl
{
    public static readonly StyledProperty<string?> HeaderTitleProperty =
        AvaloniaProperty.Register<LibraryTreeView, string?>(nameof(HeaderTitle));

    public static readonly StyledProperty<object?> ToolbarProperty =
        AvaloniaProperty.Register<LibraryTreeView, object?>(nameof(Toolbar));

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
    private LibraryWorkspaceViewModel? _workspace;
    private bool _syncingSelection;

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
        BuiltInTree.ContextRequested += OnBuiltInTreeContextRequested;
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

    internal void BeginActiveDrag(LibraryItemNodeViewModel item) => _drag.BeginActiveDrag(item);

    internal DataFormat<string> ItemIdFormat => _drag.ItemIdFormat;

    public string? HeaderTitle
    {
        get => GetValue(HeaderTitleProperty);
        set => SetValue(HeaderTitleProperty, value);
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
            _workspace.TreeSelectionSyncRequested += OnTreeSelectionSyncRequested;
            SyncTreeSelectionFromWorkspace(revealBuiltIn: false);
        }
    }

    private void UnsubscribeWorkspace()
    {
        if (_workspace is null)
        {
            return;
        }

        _workspace.TreeSelectionSyncRequested -= OnTreeSelectionSyncRequested;
        _workspace = null;
    }

    private void OnTreeSelectionSyncRequested(bool revealBuiltIn) =>
        SyncTreeSelectionFromWorkspace(revealBuiltIn);

    private void SyncTreeSelectionFromWorkspace(bool revealBuiltIn)
    {
        if (_workspace is null)
        {
            return;
        }

        _syncingSelection = true;
        try
        {
            SyncCustomTreeSelection(_workspace);
            SyncBuiltInTreeSelection(_workspace, revealBuiltIn);
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private void SyncCustomTreeSelection(LibraryWorkspaceViewModel workspace)
    {
        var desiredPrimary = workspace.SelectedNode;
        var desired = workspace.SelectedNodes;
        if (ReferenceEquals(LibraryTree.SelectedItem, desiredPrimary)
            && SelectedItemsMatch(LibraryTree.SelectedItems, desired, desiredPrimary))
        {
            return;
        }

        LibraryTree.SelectedItems.Clear();
        if (desiredPrimary is not null)
        {
            LibraryTree.SelectedItems.Add(desiredPrimary);
        }

        foreach (var node in desired.Where(node =>
                     !ReferenceEquals(node, desiredPrimary) && !LibraryTree.SelectedItems.Contains(node)))
        {
            LibraryTree.SelectedItems.Add(node);
        }

        if (desiredPrimary is null)
        {
            LibraryTree.SelectedItem = null;
        }
    }

    private static bool SelectedItemsMatch(
        System.Collections.IList selectedItems,
        IReadOnlyList<ViewModelBase> desired,
        ViewModelBase? desiredPrimary)
    {
        var current = selectedItems.OfType<ViewModelBase>().ToList();
        if (desired.Count == 0)
        {
            return current.Count == 0;
        }

        if (current.Count != desired.Count)
        {
            return false;
        }

        if (desiredPrimary is not null
            && (current.Count == 0 || !ReferenceEquals(current[0], desiredPrimary)))
        {
            return false;
        }

        return desired.All(node => current.Contains(node));
    }

    private void SyncBuiltInTreeSelection(LibraryWorkspaceViewModel workspace, bool revealBuiltIn)
    {
        if (!ReferenceEquals(BuiltInTree.SelectedItem, workspace.SelectedBuiltInNode))
        {
            BuiltInTree.SelectedItem = workspace.SelectedBuiltInNode;
        }

        if (revealBuiltIn && workspace.SelectedBuiltInNode is { } builtIn)
        {
            Dispatcher.UIThread.Post(() => RevealBuiltInRow(builtIn), DispatcherPriority.Loaded);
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
        if (_syncingSelection || _workspace is null || _workspace.IsMutatingTree)
        {
            return;
        }

        var selected = LibraryTree.SelectedItems.OfType<ViewModelBase>().ToList();
        var primary = LibraryTree.SelectedItem as ViewModelBase;
        _ = _workspace.HandleCustomTreeSelectionChangedAsync(selected, primary);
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

        _syncingSelection = true;
        try
        {
            LibraryTree.SelectedItems.Clear();
        }
        finally
        {
            _syncingSelection = false;
        }

        LibraryTree.SelectedItem = node;
    }

    private void OnTreePointerMoved(object? sender, PointerEventArgs e) => _drag.OnPointerMoved(e);

    private void OnTreePointerReleased(object? sender, PointerReleasedEventArgs e) => _drag.OnPointerReleased();

    private static void OnTreeDoubleTapped(object? sender, TappedEventArgs e) =>
        TreeViewInteractionHelper.TryToggleOnDoubleTap(
            e,
            node => node is ILibraryGroupNode { Items.Count: > 0 });

    private void OnBuiltInTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncingSelection
            || _workspace is null
            || _workspace.IsMutatingTree
            || !BuiltInTree.IsVisible)
        {
            return;
        }

        if (BuiltInTree.SelectedItem is LibraryBuiltInItemNodeViewModel item)
        {
            _ = _workspace.SelectBuiltInNodeAsync(item);
            return;
        }

        _syncingSelection = true;
        try
        {
            SyncBuiltInTreeSelection(_workspace, revealBuiltIn: false);
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private static void OnBuiltInTreeDoubleTapped(object? sender, TappedEventArgs e) =>
        TreeViewInteractionHelper.TryToggleOnDoubleTap(
            e,
            node => node is LibraryBuiltInGroupNodeViewModel { HasChildren: true });

    private void OnBuiltInTreeContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.TryGetPosition(BuiltInTree, out var position))
        {
            if (TreeViewInteractionHelper.FindNodeAt<ViewModelBase>(BuiltInTree, position)
                is not LibraryBuiltInItemNodeViewModel)
            {
                e.Handled = true;
            }

            return;
        }

        if (BuiltInTree.SelectedItem is not LibraryBuiltInItemNodeViewModel)
        {
            e.Handled = true;
        }
    }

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
