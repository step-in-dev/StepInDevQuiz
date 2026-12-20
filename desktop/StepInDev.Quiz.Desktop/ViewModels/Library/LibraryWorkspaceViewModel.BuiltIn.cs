using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

public abstract partial class LibraryWorkspaceViewModel
{
    private readonly LibraryBuiltInState _builtIn = new();
    private string? _openingBuiltInId;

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
    public partial LibraryBuiltInItemNodeViewModel? SelectedBuiltInNode { get; set; }

    public ObservableCollection<ViewModelBase> BuiltInRoots => _builtIn.Roots;

    public abstract string CustomSectionTitle { get; }

    public abstract string EmptyCustomText { get; }

    public virtual string BuiltInSectionTitle => "ВСТРОЕННЫЕ";

    public virtual bool HasBuiltInCatalog => false;

    public virtual bool SupportsSort => true;

    public bool HasCustomNodes => TreeRoots.Count > 0;

    public bool HasBuiltInNodes => BuiltInRoots.Count > 0;

    public bool HasNoSearchResults => HasSearchText && !HasCustomNodes && !HasBuiltInNodes;

    public bool ShowCustomEmptyState => !HasSearchText && !HasCustomNodes;

    public bool ShowCustomSection => !HasNoSearchResults && (!HasSearchText || HasCustomNodes);

    public bool ShowBuiltInSection => HasBuiltInCatalog && !HasNoSearchResults && (!HasSearchText || HasBuiltInNodes);

    public bool ShowSectionDivider => ShowCustomSection && ShowBuiltInSection;

    public bool IsBuiltInItemSelected => SelectedBuiltInNode is not null;

    protected virtual string? OpenedBuiltInId => null;

    protected virtual bool MatchesAdditionalFilter(LibraryItemNodeViewModel item) => true;

    protected virtual (IReadOnlyList<ViewModelBase> Roots, int ItemCount) BuildBuiltInProjection(
        IReadOnlyDictionary<string, bool> groupExpanded,
        bool isSearching,
        string searchText) => ([], 0);

    protected virtual Task OpenBuiltInItemAsync(LibraryBuiltInItemNodeViewModel item) => Task.CompletedTask;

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

    public async Task SelectBuiltInNodeAsync(LibraryBuiltInItemNodeViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (ReferenceEquals(SelectedBuiltInNode, item)
            && (OpenedBuiltInId == item.Id || _openingBuiltInId == item.Id))
        {
            return;
        }

        try
        {
            SuppressSelectionHandler = true;
            try
            {
                ClearCustomSelectionCore();
            }
            finally
            {
                SuppressSelectionHandler = false;
            }

            SelectedBuiltInNode = item;
            RevealBuiltInNode(item);
            _openingBuiltInId = item.Id;
            await EnsureCurrentSavedAsync();
            if (!ReferenceEquals(SelectedBuiltInNode, item))
            {
                return;
            }

            await OpenBuiltInItemAsync(item);
        }
        catch (Exception ex)
        {
            NotifyCaughtError(ex);
            RestoreBuiltInOrCustomSelection();
        }
        finally
        {
            if (_openingBuiltInId == item.Id)
            {
                _openingBuiltInId = null;
            }
        }
    }

    public void ClearBuiltInSelection()
    {
        if (SelectedBuiltInNode is null)
        {
            return;
        }

        SelectedBuiltInNode = null;
    }

    public void ClearAllTreeSelection()
    {
        SuppressSelectionHandler = true;
        try
        {
            SelectedNode = null;
            SetSelectedNodes([]);
            SelectedBuiltInNode = null;
        }
        finally
        {
            SuppressSelectionHandler = false;
        }
    }

    protected void RebuildBuiltInTree(bool revealSelected)
    {
        if (!HasBuiltInCatalog)
        {
            return;
        }

        var selected = _builtIn.Rebuild(
            (expanded, isSearching) => BuildBuiltInProjection(expanded, isSearching, SearchText),
            SearchText,
            BuiltInSelectionIdToRestore());
        BuiltInItemCount = _builtIn.ItemCount;
        SelectedBuiltInNode = selected;
        if (selected is not null && revealSelected)
        {
            RevealBuiltInNode(selected);
        }

        NotifySectionVisibilityChanged();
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

    protected void RestoreBuiltInOrCustomSelection()
    {
        if (OpenedBuiltInId is string builtInId && FindBuiltInNode(builtInId) is { } builtIn)
        {
            SuppressSelectionHandler = true;
            try
            {
                ClearCustomSelectionCore();
            }
            finally
            {
                SuppressSelectionHandler = false;
            }

            SelectedBuiltInNode = builtIn;
            RevealBuiltInNode(builtIn);
            return;
        }

        SelectedBuiltInNode = null;
        RestoreSelectionToOpenedItem();
    }

    private string? BuiltInSelectionIdToRestore() =>
        SelectedNode is null ? OpenedBuiltInId ?? SelectedBuiltInNode?.Id : null;

    private void ClearCustomSelectionCore()
    {
        SelectedNode = null;
        SetSelectedNodes([]);
    }
}
