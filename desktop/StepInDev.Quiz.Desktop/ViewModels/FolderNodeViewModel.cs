using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class FolderNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    public FolderNodeViewModel(Guid id, string name)
    {
        Id = id;
        Name = name;
    }

    public Guid Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    public ObservableCollection<QuizNodeViewModel> Quizzes { get; } = [];
}
