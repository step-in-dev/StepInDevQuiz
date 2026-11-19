using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class LibraryItemNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    protected LibraryItemNodeViewModel(Guid id, Guid? folderId, string displayTitle)
    {
        Id = id;
        FolderId = folderId;
        DisplayTitle = displayTitle;
    }

    public Guid Id { get; }

    public Guid? FolderId { get; protected set; }

    [ObservableProperty]
    public partial string DisplayTitle { get; set; }

    /// <summary>Unused for items; present so TreeViewItem IsExpanded binding is safe.</summary>
    public bool IsExpanded { get; set; }

    public void UpdateTitle(string title) => DisplayTitle = FormatDisplayTitle(title);

    protected abstract string FormatDisplayTitle(string title);
}
