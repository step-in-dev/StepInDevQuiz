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

    /// <summary>
    /// Shows the projection with minimal collection changes: shown folder nodes are reused by id and rows
    /// are inserted/removed/moved in place, so the TreeView keeps the containers of unchanged rows
    /// (search typing would otherwise rebuild every row). The handler follows folders in and out.
    /// </summary>
    public void ShowProjection(LibraryTreeProjectionResult projection, PropertyChangedEventHandler folderChanged)
    {
        var shown = RootFolders().ToDictionary(folder => folder.Id);
        var target = new List<ViewModelBase>(projection.Roots.Count);
        foreach (var root in projection.Roots)
        {
            if (root is LibraryFolderNodeViewModel projected && shown.Remove(projected.Id, out var folder))
            {
                folder.Name = projected.Name;
                folder.IsExpanded = projected.IsExpanded;
                SyncInPlace(folder.Items, projected.Items);
                target.Add(folder);
                continue;
            }

            if (root is LibraryFolderNodeViewModel added)
            {
                added.PropertyChanged += folderChanged;
            }

            target.Add(root);
        }

        foreach (var removed in shown.Values)
        {
            removed.PropertyChanged -= folderChanged;
        }

        IsFiltered = projection.IsFiltered;
        SyncInPlace(Roots, target);
    }

    private static void SyncInPlace<T>(ObservableCollection<T> list, IReadOnlyList<T> target)
        where T : class
    {
        var keep = new HashSet<T>(target, ReferenceEqualityComparer.Instance);
        for (var i = list.Count - 1; i >= 0; i--)
        {
            if (!keep.Contains(list[i]))
            {
                list.RemoveAt(i);
            }
        }

        for (var i = 0; i < target.Count; i++)
        {
            if (i < list.Count && ReferenceEquals(list[i], target[i]))
            {
                continue;
            }

            var from = IndexOfReference(list, target[i], i);
            if (from >= 0)
            {
                list.Move(from, i);
            }
            else
            {
                list.Insert(i, target[i]);
            }
        }
    }

    private static int IndexOfReference<T>(ObservableCollection<T> list, T value, int start)
        where T : class
    {
        for (var i = start; i < list.Count; i++)
        {
            if (ReferenceEquals(list[i], value))
            {
                return i;
            }
        }

        return -1;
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

    /// <summary>The shown item, or the shown folder when the item is absent or hidden by the search.</summary>
    public ViewModelBase? FindSelectionTarget(Guid? itemId, Guid? folderId) =>
        (itemId is Guid id ? FindVisibleItem(id) : null) as ViewModelBase
        ?? (folderId is Guid shownFolderId ? FindFolder(shownFolderId) : null);

    /// <summary>
    /// Rows are updated in place, so the TreeView keeps its multi-selection while the primary row stays
    /// selected; mirror it (minus removed rows). A new primary row collapses the TreeView selection to it.
    /// </summary>
    public IReadOnlyList<ViewModelBase> SelectionAfterProjection(
        ViewModelBase? currentPrimary,
        IReadOnlyList<ViewModelBase> currentSelection,
        ViewModelBase? target)
    {
        if (target is not null && ReferenceEquals(currentPrimary, target))
        {
            var shown = EnumerateInDisplayOrder().ToHashSet();
            return [.. currentSelection.Where(shown.Contains)];
        }

        return target is null ? [] : [target];
    }

    /// <summary>Collapsed ids to save after <paramref name="expandedFolderId"/> was expanded to reveal a row.</summary>
    public Guid[] CollapsedFolderIdsExpanding(Guid expandedFolderId) =>
        (IsFiltered ? [.. CollapsedFolderIds] : CollapsedFolderIdsAfterRebuild())
        .Where(id => id != expandedFolderId)
        .ToArray();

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
