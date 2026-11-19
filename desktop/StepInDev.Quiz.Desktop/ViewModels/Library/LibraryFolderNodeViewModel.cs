using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class LibraryFolderNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    public LibraryFolderNodeViewModel(Guid id, string name)
    {
        Id = id;
        Name = name;
    }

    public Guid Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    public ObservableCollection<LibraryItemNodeViewModel> Items { get; } = [];
}
