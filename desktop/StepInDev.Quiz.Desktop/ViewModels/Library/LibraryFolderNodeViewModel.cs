using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class LibraryFolderNodeViewModel : ViewModelBase, ILibraryGroupNode
{
    public LibraryFolderNodeViewModel(Guid id, string name)
    {
        Id = id;
        Name = name;
        Items.CollectionChanged += (_, _) => ItemCount = Items.Count;
    }

    public Guid Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    [ObservableProperty]
    public partial int ItemCount { get; set; }

    public ObservableCollection<LibraryItemNodeViewModel> Items { get; } = [];
}
