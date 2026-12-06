using System.Collections.ObjectModel;
using System.ComponentModel;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Displayed tree roots plus the cached library snapshot they are projected from, so search and
/// sort changes re-project in memory and lookups still find items hidden by a search.
/// </summary>
public sealed class LibraryTreeState
{
    private List<LibraryItemNodeViewModel> _items = [];

    public ObservableCollection<ViewModelBase> Roots { get; } = [];

    public IReadOnlyList<(Guid Id, string Name)> Folders { get; private set; } = [];

    public IReadOnlyList<LibraryItemNodeViewModel> Items => _items;

    /// <summary>True while <see cref="Roots"/> shows a search result (folders forced open).</summary>
    public bool IsFiltered { get; set; }

    public HashSet<Guid> CollapsedFolderIds { get; set; } = [];

    /// <summary>
    /// Records the fold state before the disk write so a re-projection mid-write keeps it. The returned
    /// rollback restores the previous set after a failed write, so the next rebuild retries the save.
    /// </summary>
    public Action RecordCollapsedFolderIds(IEnumerable<Guid> collapsed)
    {
        var previous = CollapsedFolderIds;
        HashSet<Guid> pending = [.. collapsed];
        CollapsedFolderIds = pending;
        return () =>
        {
            if (ReferenceEquals(CollapsedFolderIds, pending))
            {
                CollapsedFolderIds = previous;
            }
        };
    }

    public void SetSnapshot(IReadOnlyList<(Guid Id, string Name)> folders, IEnumerable<LibraryItemNodeViewModel> items)
    {
        Folders = folders;
        _items = [.. items];
    }

    public LibraryTreeProjectionResult Project(LibrarySortOrder sortOrder, string searchText)
    {
        // Filtered trees force folders open, so only an unfiltered tree carries the user's fold state.
        var expanded = IsFiltered
            ? null
            : RootFolders().ToDictionary(folder => folder.Id, folder => folder.IsExpanded);
        return LibraryTreeProjection.BuildRoots(Folders, _items, sortOrder, searchText, CollapsedFolderIds, expanded);
    }

    /// <summary>Replaces <see cref="Roots"/>, moving the folder change handler from old folder nodes to new ones.</summary>
    public void ShowProjection(LibraryTreeProjectionResult projection, PropertyChangedEventHandler folderChanged)
    {
        foreach (var folder in RootFolders())
        {
            folder.PropertyChanged -= folderChanged;
        }

        Roots.Clear();
        IsFiltered = projection.IsFiltered;
        foreach (var folder in projection.Folders)
        {
            folder.PropertyChanged += folderChanged;
        }

        foreach (var root in projection.Roots)
        {
            Roots.Add(root);
        }
    }

    public bool IsHiddenTarget(LibraryTreeProjectionResult projection, Guid? itemId, Guid? folderId)
    {
        var itemHidden = itemId is Guid id
            && _items.Any(item => item.Id == id)
            && !projection.Roots.Any(root => root is LibraryItemNodeViewModel item && item.Id == id)
            && !projection.Folders.Any(folder => folder.Items.Any(item => item.Id == id));
        var folderHidden = folderId is Guid fid
            && Folders.Any(folder => folder.Id == fid)
            && projection.Folders.All(folder => folder.Id != fid);
        return itemHidden || folderHidden;
    }

    public IEnumerable<LibraryFolderNodeViewModel> RootFolders() => Roots.OfType<LibraryFolderNodeViewModel>();

    public LibraryFolderNodeViewModel? FindFolder(Guid folderId) =>
        RootFolders().FirstOrDefault(folder => folder.Id == folderId);

    /// <summary>
    /// Finds the item in the cached snapshot (including ones hidden by the search). The snapshot is
    /// the source of truth: during a rebuild <see cref="Roots"/> still holds the previous nodes.
    /// </summary>
    public LibraryItemNodeViewModel? FindItem(Guid itemId) =>
        _items.FirstOrDefault(item => item.Id == itemId) ?? FindVisibleItem(itemId);

    public LibraryItemNodeViewModel? FindVisibleItem(Guid itemId)
    {
        foreach (var root in Roots)
        {
            if (root is LibraryItemNodeViewModel item && item.Id == itemId)
            {
                return item;
            }

            if (root is LibraryFolderNodeViewModel folder)
            {
                var nested = folder.Items.FirstOrDefault(node => node.Id == itemId);
                if (nested is not null)
                {
                    return nested;
                }
            }
        }

        return null;
    }

    /// <summary>All items of the folder, including ones hidden by the current search.</summary>
    public IEnumerable<LibraryItemNodeViewModel> ItemsInFolder(LibraryFolderNodeViewModel folder) =>
        folder.Items.Union(_items.Where(item => item.FolderId == folder.Id));

    public IEnumerable<ViewModelBase> EnumerateInDisplayOrder()
    {
        foreach (var root in Roots)
        {
            yield return root;

            if (root is LibraryFolderNodeViewModel folder)
            {
                foreach (var item in folder.Items)
                {
                    yield return item;
                }
            }
        }
    }

    public Guid[] CollectCollapsedFolderIds() =>
        RootFolders()
            .Where(folder => !folder.IsExpanded)
            .Select(folder => folder.Id)
            .ToArray();

    public Guid[] CollapsedFolderIdsAfterRebuild()
    {
        var treeFolders = RootFolders().ToList();
        var presentIds = treeFolders.Select(folder => folder.Id).ToHashSet();
        return treeFolders
            .Where(folder => !folder.IsExpanded)
            .Select(folder => folder.Id)
            .Union(CollapsedFolderIds.Where(presentIds.Contains))
            .ToArray();
    }
}
