using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class LibraryItemNodeViewModel : ViewModelBase, IExpandableTreeNode
{
    protected LibraryItemNodeViewModel(Guid id, Guid? folderId, string displayTitle)
    {
        Id = id;
        FolderId = folderId;
        DisplayTitle = displayTitle;
        TreeTitle = displayTitle;
    }

    public Guid Id { get; }

    public Guid? FolderId { get; protected set; }

    public DateTimeOffset UpdatedAt { get; protected set; }

    public DateTimeOffset? CreatedAt { get; protected set; }

    /// <summary>Activity timestamp for «Недавно проведённые»; null when the item was never taken.</summary>
    public virtual DateTimeOffset? SortActivityAt => null;

    public string SearchCode { get; protected set; } = string.Empty;

    public virtual bool IsPracticeMode => false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNotReadyIndicator))]
    public partial bool IsReady { get; set; } = true;

    public bool ShowNotReadyIndicator => !IsReady;

    /// <summary>Full title, used by dialogs, exports, search, and sorting.</summary>
    [ObservableProperty]
    public partial string DisplayTitle { get; set; }

    /// <summary>Title shown in the tree row; may omit a suffix rendered as <see cref="VariantBadgeText"/>.</summary>
    [ObservableProperty]
    public partial string TreeTitle { get; set; }

    [ObservableProperty]
    public partial string ToolTipText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasVariantBadge), nameof(BadgeText), nameof(HasBadge))]
    public partial string VariantBadgeText { get; set; } = string.Empty;

    public bool HasVariantBadge => !string.IsNullOrEmpty(VariantBadgeText);

    public virtual string BadgeText => VariantBadgeText;

    public virtual bool HasBadge => HasVariantBadge;

    /// <summary>Unused for items; present so TreeViewItem IsExpanded binding is safe.</summary>
    public bool IsExpanded { get; set; }

    protected string? ToolTipFolderName { get; private set; }

    protected TimeSpan ToolTipDisplayOffset { get; private set; } = DateTimeOffset.Now.Offset;

    private bool _hasToolTipDisplayOffset;

    /// <summary>
    /// Folder line (date modes only) plus the calendar offset used for date lines —
    /// same basis as date-bucket classification.
    /// </summary>
    public void ApplyToolTipContext(string? folderName, TimeSpan displayOffset)
    {
        var folderChanged = !string.Equals(ToolTipFolderName, folderName, StringComparison.Ordinal);
        var offsetChanged = !_hasToolTipDisplayOffset || ToolTipDisplayOffset != displayOffset;
        if (!folderChanged && !offsetChanged)
        {
            return;
        }

        ToolTipFolderName = folderName;
        ToolTipDisplayOffset = displayOffset;
        _hasToolTipDisplayOffset = true;
        RefreshToolTip();
    }

    public void UpdateFolderId(Guid? folderId) => FolderId = folderId;

    public void UpdateTitle(string title)
    {
        DisplayTitle = FormatDisplayTitle(title);
        TreeTitle = DisplayTitle;
        VariantBadgeText = string.Empty;
        RefreshToolTip();
    }

    public void MarkUpdated(DateTimeOffset updatedAt)
    {
        UpdatedAt = updatedAt;
        RefreshToolTip();
    }

    public void ApplyVariantDisplay(string treeTitle, string variantBadgeText)
    {
        TreeTitle = treeTitle;
        VariantBadgeText = variantBadgeText;
    }

    protected abstract string FormatDisplayTitle(string title);

    protected abstract void RefreshToolTip();
}
