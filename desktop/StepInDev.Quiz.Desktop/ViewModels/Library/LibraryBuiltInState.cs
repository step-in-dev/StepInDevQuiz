using System.Collections.ObjectModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>Built-in catalog tree: nested groups, fold memory, and search rebuilds.</summary>
public sealed class LibraryBuiltInState
{
    private readonly Dictionary<string, bool> _groupExpanded = [];

    public ObservableCollection<ViewModelBase> Roots { get; } = [];

    public bool WasSearching { get; private set; }

    public int ItemCount { get; private set; }

    public IReadOnlyDictionary<string, bool> GroupExpanded => _groupExpanded;

    public LibraryBuiltInItemNodeViewModel? Rebuild(
        Func<IReadOnlyDictionary<string, bool>, bool, (IReadOnlyList<ViewModelBase> Roots, int ItemCount)> project,
        string? searchText,
        string? selectedBuiltInId)
    {
        var isSearching = !string.IsNullOrWhiteSpace(searchText);
        if (!WasSearching)
        {
            SnapshotExpansion(Roots);
        }

        var (roots, itemCount) = project(_groupExpanded, isSearching);
        Roots.Clear();
        foreach (var root in roots)
        {
            Roots.Add(root);
        }

        ItemCount = itemCount;
        WasSearching = isSearching;
        return selectedBuiltInId is null ? null : FindItem(selectedBuiltInId);
    }

    public LibraryBuiltInItemNodeViewModel? FindItem(string id) => FindItem(Roots, id);

    public bool ExpandAncestorsOf(ViewModelBase target) => ExpandAncestorsOf(Roots, target);

    private void SnapshotExpansion(IEnumerable<ViewModelBase> nodes)
    {
        foreach (var node in nodes)
        {
            if (node is not LibraryBuiltInGroupNodeViewModel group)
            {
                continue;
            }

            _groupExpanded[group.Key] = group.IsExpanded;
            SnapshotExpansion(group.Items);
        }
    }

    private static LibraryBuiltInItemNodeViewModel? FindItem(IEnumerable<ViewModelBase> nodes, string id)
    {
        foreach (var node in nodes)
        {
            if (node is LibraryBuiltInItemNodeViewModel item && item.Id == id)
            {
                return item;
            }

            if (node is LibraryBuiltInGroupNodeViewModel group
                && FindItem(group.Items, id) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    private static bool ExpandAncestorsOf(IEnumerable<ViewModelBase> nodes, ViewModelBase target)
    {
        foreach (var node in nodes)
        {
            if (ReferenceEquals(node, target))
            {
                return true;
            }

            if (node is LibraryBuiltInGroupNodeViewModel group && ExpandAncestorsOf(group.Items, target))
            {
                group.IsExpanded = true;
                return true;
            }
        }

        return false;
    }
}
