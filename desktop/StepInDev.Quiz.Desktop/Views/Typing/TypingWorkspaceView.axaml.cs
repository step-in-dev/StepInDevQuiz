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
    }

    private void OnLibrarySelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not TypingWorkspaceViewModel workspace
            || sender is not ListBox { SelectedItem: TypingTreeNodeViewModel node })
        {
            return;
        }

        workspace.SelectedNode = node;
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
