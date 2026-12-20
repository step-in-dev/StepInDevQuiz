using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class TypingWorkspaceView : UserControl
{
    public TypingWorkspaceView()
    {
        InitializeComponent();
        MoveToFolderMenu.SubmenuOpened += OnMoveToFolderOpened;
        SearchBox.KeyDown += OnSearchBoxKeyDown;
        WireTree(CustomTree, OnCustomTreeSelectionChanged);
        WireTree(BuiltInTree, OnBuiltInTreeSelectionChanged);
    }

    private void WireTree(TreeView tree, EventHandler<SelectionChangedEventArgs> selectionChanged)
    {
        tree.SelectionChanged += selectionChanged;
        tree.AddHandler(InputElement.DoubleTappedEvent, OnTreeDoubleTapped);
        tree.AddHandler(InputElement.PointerPressedEvent, OnTreePointerPressed, handledEventsToo: true);
    }

    private void OnSearchBoxKeyDown(object? sender, KeyEventArgs e) =>
        TreeViewInteractionHelper.HandleSearchEscape(
            e,
            () => DataContext is TypingWorkspaceViewModel { HasSearchText: true },
            () =>
            {
                if (DataContext is TypingWorkspaceViewModel workspace)
                {
                    workspace.SearchText = string.Empty;
                }
            });

    private void OnCustomTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not TypingWorkspaceViewModel workspace
            || !CustomTree.IsVisible
            || CustomTree.SelectedItem is not TypingTreeNodeViewModel node)
        {
            return;
        }

        if (node is TypingCustomTextNodeViewModel or TypingFolderNodeViewModel)
        {
            workspace.SelectedNode = node;
        }
    }

    private void OnBuiltInTreeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not TypingWorkspaceViewModel workspace || !BuiltInTree.IsVisible)
        {
            return;
        }

        if (BuiltInTree.SelectedItem is TypingBuiltInTextNodeViewModel text)
        {
            workspace.SelectedNode = text;
            return;
        }

        if (BuiltInTree.SelectedItem is TypingBuiltInGroupNodeViewModel)
        {
            BuiltInTree.SelectedItem = workspace.SelectedBuiltInNode;
        }
    }

    private static void OnTreeDoubleTapped(object? sender, TappedEventArgs e) =>
        TreeViewInteractionHelper.TryToggleOnDoubleTap(
            e,
            node => node is TypingTreeNodeViewModel { HasChildren: true });

    private void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not TreeView tree
            || DataContext is not TypingWorkspaceViewModel workspace
            || !e.GetCurrentPoint(tree).Properties.IsRightButtonPressed)
        {
            return;
        }

        var node = TreeViewInteractionHelper.FindNodeAt<TypingTreeNodeViewModel>(
            tree, e.GetPosition(tree));
        if (node is TypingCustomTextNodeViewModel or TypingFolderNodeViewModel
            or TypingBuiltInTextNodeViewModel)
        {
            workspace.SelectedNode = node;
            tree.SelectedItem = node;
        }
    }

    private void OnMoveToFolderOpened(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not TypingWorkspaceViewModel workspace)
        {
            return;
        }

        MoveToFolderMenu.Items.Clear();
        foreach (var folder in workspace.Folders)
        {
            var item = new MenuItem { Header = folder.Name };
            var folderId = folder.Id;
            item.Click += async (_, _) =>
                await workspace.MoveSelectedToFolderCommand.ExecuteAsync(folderId);
            MoveToFolderMenu.Items.Add(item);
        }
    }
}
