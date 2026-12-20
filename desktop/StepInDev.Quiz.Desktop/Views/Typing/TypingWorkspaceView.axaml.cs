using Avalonia.Controls;
using Avalonia.Interactivity;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Views;

public partial class TypingWorkspaceView : UserControl
{
    public TypingWorkspaceView()
    {
        InitializeComponent();
        MoveToFolderMenu.SubmenuOpened += OnMoveToFolderOpened;
        CustomList.ContainerPrepared += OnLibraryContainerPrepared;
        BuiltInList.ContainerPrepared += OnLibraryContainerPrepared;
    }

    private void OnLibrarySelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not TypingWorkspaceViewModel workspace
            || sender is not ListBox list
            || list.SelectedItem is not TypingTreeNodeViewModel node)
        {
            return;
        }

        if (node.IsHeader)
        {
            RestoreOpenSelection(list, workspace.SelectedNode);
            return;
        }

        workspace.SelectedNode = node;
    }

    private static void RestoreOpenSelection(ListBox list, TypingTreeNodeViewModel? selected)
    {
        list.SelectedItem = selected is not null && list.Items.Contains(selected)
            ? selected
            : null;
    }

    private static void OnLibraryContainerPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is not ListBoxItem item)
        {
            return;
        }

        var node = item.DataContext as TypingTreeNodeViewModel;
        item.Classes.Set("typing-header", node?.IsHeader == true);
        item.Classes.Set("typing-section-header", node?.IsSectionHeader == true);
        item.Classes.Set("typing-group-header", node?.IsGroupHeader == true);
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
