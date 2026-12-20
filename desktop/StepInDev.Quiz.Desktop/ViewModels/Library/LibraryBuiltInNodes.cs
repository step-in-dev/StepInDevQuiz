using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public partial class LibraryBuiltInGroupNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    public LibraryBuiltInGroupNodeViewModel(
        string key,
        string title,
        bool isPrimaryGroup,
        bool isExpanded = false)
    {
        Key = key;
        Title = title;
        IsPrimaryGroup = isPrimaryGroup;
        IsExpanded = isExpanded;
    }

    public string Key { get; }

    public string Title { get; }

    public bool IsPrimaryGroup { get; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial int LeafCount { get; set; }

    public ObservableCollection<ViewModelBase> Items { get; } = [];

    public bool HasChildren => Items.Count > 0;
}

public class LibraryBuiltInItemNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    public LibraryBuiltInItemNodeViewModel(string id, string displayTitle, string searchCode, string toolTipText)
    {
        Id = id;
        DisplayTitle = displayTitle;
        SearchCode = searchCode;
        ToolTipText = toolTipText;
    }

    public string Id { get; }

    public string DisplayTitle { get; }

    public string SearchCode { get; }

    public string ToolTipText { get; }

    public bool IsExpanded { get; set; }

    public virtual bool IsPracticeMode => false;

    public virtual string BadgeText => string.Empty;

    public bool HasBadge => !string.IsNullOrEmpty(BadgeText);
}
