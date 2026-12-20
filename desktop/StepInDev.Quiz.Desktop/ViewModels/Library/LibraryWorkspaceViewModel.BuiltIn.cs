using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class LibraryWorkspaceViewModel
{
    private readonly LibraryBuiltInState _builtIn = new();

    [ObservableProperty]
    public partial bool IsCustomSectionExpanded { get; set; } = true;

    [ObservableProperty]
    public partial bool IsBuiltInSectionExpanded { get; set; } = true;

    [ObservableProperty]
    public partial int CustomItemCount { get; private set; }

    [ObservableProperty]
    public partial int BuiltInItemCount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBuiltInItemSelected))]
    public partial LibraryBuiltInItemNodeViewModel? SelectedBuiltInNode { get; private set; }

    public ObservableCollection<ViewModelBase> BuiltInRoots => _builtIn.Roots;

    public abstract string CustomSectionTitle { get; }

    public abstract string EmptyCustomText { get; }

    public virtual string BuiltInSectionTitle => "ВСТРОЕННЫЕ";

    public virtual bool HasBuiltInCatalog => false;

    public bool HasCustomNodes => TreeRoots.Count > 0;

    public bool HasBuiltInNodes => BuiltInRoots.Count > 0;

    public bool HasNoSearchResults => HasSearchText && !HasCustomNodes && !HasBuiltInNodes;

    public bool ShowCustomEmptyState => !HasSearchText && !HasCustomNodes;

    public bool ShowCustomSection => !HasNoSearchResults && (!HasSearchText || HasCustomNodes);

    public bool ShowBuiltInSection => HasBuiltInCatalog && !HasNoSearchResults && (!HasSearchText || HasBuiltInNodes);

    public bool ShowSectionDivider => ShowCustomSection && ShowBuiltInSection;

    public bool IsBuiltInItemSelected => SelectedBuiltInNode is not null;

    protected virtual bool MatchesAdditionalFilter(LibraryItemNodeViewModel item) => true;

    protected virtual (IReadOnlyList<ViewModelBase> Roots, int ItemCount) BuildBuiltInProjection(
        IReadOnlyDictionary<string, bool> groupExpanded,
        bool isSearching,
        string searchText) => ([], 0);

    protected virtual Task OpenBuiltInItemAsync(string builtInId, int navigationVersion) =>
        Task.CompletedTask;

    public LibraryBuiltInItemNodeViewModel? FindBuiltInNode(string id) => _builtIn.FindItem(id);

    public void RevealBuiltInNode(LibraryBuiltInItemNodeViewModel? node)
    {
        if (node is null)
        {
            return;
        }

        _builtIn.ExpandAncestorsOf(node);
        IsBuiltInSectionExpanded = true;
    }

    public Task SelectBuiltInNodeAsync(LibraryBuiltInItemNodeViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return NavigateToAsync(LibraryTarget.BuiltInItem(item.Id));
    }

    protected void RebuildBuiltInTree(bool revealSelected)
    {
        if (!HasBuiltInCatalog)
        {
            return;
        }

        IsMutatingTree = true;
        try
        {
            var selectedId = ActiveTarget.Kind == LibraryTargetKind.BuiltInItem ? ActiveTarget.Key : null;
            var selected = _builtIn.Rebuild(
                (expanded, isSearching) => BuildBuiltInProjection(expanded, isSearching, SearchText),
                SearchText,
                selectedId);
            BuiltInItemCount = _builtIn.ItemCount;
            SelectedBuiltInNode = selected;
            if (selected is not null && revealSelected)
            {
                RevealBuiltInNode(selected);
            }

            NotifySectionVisibilityChanged();
        }
        finally
        {
            IsMutatingTree = false;
            RequestTreeSelectionSync(revealBuiltIn: revealSelected && SelectedBuiltInNode is not null);
        }
    }

    protected void NotifySectionVisibilityChanged()
    {
        OnPropertyChanged(nameof(HasCustomNodes));
        OnPropertyChanged(nameof(HasBuiltInNodes));
        OnPropertyChanged(nameof(HasNoSearchResults));
        OnPropertyChanged(nameof(ShowCustomEmptyState));
        OnPropertyChanged(nameof(ShowCustomSection));
        OnPropertyChanged(nameof(ShowBuiltInSection));
        OnPropertyChanged(nameof(ShowSectionDivider));
    }
}
