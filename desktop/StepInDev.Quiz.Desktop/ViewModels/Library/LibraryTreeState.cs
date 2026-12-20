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
    private HashSet<LibraryDateBucket> _collapsedDateBuckets = [];
    private LibrarySortOrder? _projectedSortOrder;

    public ObservableCollection<ViewModelBase> Roots { get; } = [];

    public IReadOnlyList<(Guid Id, string Name)> Folders { get; private set; } = [];

    public IReadOnlyList<LibraryItemNodeViewModel> Items => _items;

    /// <summary>True while <see cref="Roots"/> shows a search result (folders forced open).</summary>
    public bool IsFiltered { get; set; }

    public bool IsDateGrouped { get; private set; }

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

    public LibraryTreeProjectionResult Project(
        LibrarySortOrder sortOrder,
        string searchText,
        DateTimeOffset? now = null,
        Func<LibraryItemNodeViewModel, bool>? itemFilter = null)
    {
        var willBeDateGrouped = LibraryTreeProjection.IsDateGroupedOrder(sortOrder);
        var sortChanged = _projectedSortOrder is { } previous && previous != sortOrder;

        // Filtered trees force folders open, so only an unfiltered folder tree carries fold state.
        var previousExpanded = !IsFiltered && !IsDateGrouped
            ? RootFolders().ToDictionary(folder => folder.Id, folder => folder.IsExpanded)
            : null;

        IReadOnlyDictionary<LibraryDateBucket, bool>? previousDateExpanded = null;
        if (!IsFiltered && IsDateGrouped)
        {
            _collapsedDateBuckets = RootDateGroups()
                .Where(group => !group.IsExpanded)
                .Select(group => group.Bucket)
                .ToHashSet();
            if (willBeDateGrouped && !sortChanged)
            {
                previousDateExpanded = RootDateGroups()
                    .ToDictionary(group => group.Bucket, group => group.IsExpanded);
            }
        }

        // Sort changes (including while searching) and leaving date mode must not keep stale buckets.
        if (sortChanged || !willBeDateGrouped)
        {
            _collapsedDateBuckets.Clear();
        }

        var projection = LibraryTreeProjection.BuildRoots(new LibraryTreeProjectionRequest(
            Folders,
            _items,
            sortOrder,
            searchText,
            CollapsedFolderIds,
            previousExpanded,
            _collapsedDateBuckets,
            previousDateExpanded,
            now,
            itemFilter));
        _projectedSortOrder = sortOrder;
        return projection;
    }

    /// <summary>
    /// Shows the projection with minimal collection changes: shown folder/date-group nodes are reused
    /// and rows are inserted/removed/moved in place, so the TreeView keeps unchanged containers.
    /// Returns items whose parent collection changed (Avalonia drops those from multi-selection).
    /// </summary>
    public HashSet<LibraryItemNodeViewModel> ShowProjection(
        LibraryTreeProjectionResult projection,
        PropertyChangedEventHandler folderChanged,
        TimeSpan? displayOffset = null)
    {
        ApplyToolTipContext(projection.IsDateGrouped, displayOffset ?? DateTimeOffset.Now.Offset);
        var parentsBefore = CaptureItemParents();

        var shownFolders = RootFolders().ToDictionary(folder => folder.Id);
        var shownDateGroups = RootDateGroups().ToDictionary(group => group.Bucket);
        var target = new List<ViewModelBase>(projection.Roots.Count);
        var itemSyncs = new List<(ObservableCollection<LibraryItemNodeViewModel> Live, IReadOnlyList<LibraryItemNodeViewModel> Desired)>();
        foreach (var root in projection.Roots)
        {
            if (root is LibraryFolderNodeViewModel projectedFolder
                && shownFolders.Remove(projectedFolder.Id, out var folder))
            {
                folder.Name = projectedFolder.Name;
                folder.IsExpanded = projectedFolder.IsExpanded;
                itemSyncs.Add((folder.Items, projectedFolder.Items));
                target.Add(folder);
                continue;
            }

            if (root is LibraryDateGroupNodeViewModel projectedDate
                && shownDateGroups.Remove(projectedDate.Bucket, out var dateGroup))
            {
                dateGroup.IsExpanded = projectedDate.IsExpanded;
                itemSyncs.Add((dateGroup.Items, projectedDate.Items));
                target.Add(dateGroup);
                continue;
            }

            if (root is LibraryFolderNodeViewModel added)
            {
                added.PropertyChanged += folderChanged;
            }

            target.Add(root);
        }

        // Two-pass: strip leavers (incl. departed groups) before inserts so Avalonia never sees
        // the same item mounted under two collections during a cross-bucket move.
        foreach (var removed in shownFolders.Values)
        {
            removed.PropertyChanged -= folderChanged;
            removed.Items.Clear();
        }

        foreach (var removed in shownDateGroups.Values)
        {
            removed.Items.Clear();
        }

        var keepAtRoot = target.OfType<LibraryItemNodeViewModel>()
            .ToHashSet(ReferenceEqualityComparer.Instance);
        for (var i = Roots.Count - 1; i >= 0; i--)
        {
            if (Roots[i] is LibraryItemNodeViewModel item && !keepAtRoot.Contains(item))
            {
                Roots.RemoveAt(i);
            }
        }

        foreach (var (live, desired) in itemSyncs)
        {
            RemoveMissing(live, desired);
        }

        foreach (var (live, desired) in itemSyncs)
        {
            SyncInPlace(live, desired);
        }

        IsFiltered = projection.IsFiltered;
        IsDateGrouped = projection.IsDateGrouped;
        SyncInPlace(Roots, target);

        var parentsAfter = CaptureItemParents();
        var reparented = new HashSet<LibraryItemNodeViewModel>();
        foreach (var item in _items)
        {
            parentsBefore.TryGetValue(item, out var before);
            parentsAfter.TryGetValue(item, out var after);
            if (!ReferenceEquals(before, after))
            {
                reparented.Add(item);
            }
        }

        return reparented;
    }

    private void ApplyToolTipContext(bool dateGrouped, TimeSpan displayOffset)
    {
        var folderNames = dateGrouped
            ? Folders.ToDictionary(folder => folder.Id, folder => folder.Name)
            : null;
        foreach (var item in _items)
        {
            string? name = null;
            if (folderNames is not null
                && item.FolderId is Guid fid
                && folderNames.TryGetValue(fid, out var folderName))
            {
                name = folderName;
            }

            item.ApplyToolTipContext(name, displayOffset);
        }
    }

    private Dictionary<LibraryItemNodeViewModel, object?> CaptureItemParents()
    {
        var parents = new Dictionary<LibraryItemNodeViewModel, object?>(
            _items.Count,
            ReferenceEqualityComparer.Instance);
        foreach (var item in _items)
        {
            parents[item] = null;
        }

        foreach (var root in Roots)
        {
            if (root is LibraryItemNodeViewModel rootItem)
            {
                parents[rootItem] = Roots;
            }
            else if (root is ILibraryGroupNode group)
            {
                foreach (var item in group.Items)
                {
                    parents[item] = group.Items;
                }
            }
        }

        return parents;
    }

    private static void RemoveMissing<T>(ObservableCollection<T> list, IReadOnlyList<T> target)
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
    }

    private static void SyncInPlace<T>(ObservableCollection<T> list, IReadOnlyList<T> target)
        where T : class
    {
        RemoveMissing(list, target);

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
            && !IsItemVisibleInProjection(projection, id);
        var folderHidden = !projection.IsDateGrouped
            && folderId is Guid fid
            && Folders.Any(folder => folder.Id == fid)
            && projection.Folders.All(folder => folder.Id != fid);
        return itemHidden || folderHidden;
    }

    private static bool IsItemVisibleInProjection(LibraryTreeProjectionResult projection, Guid id) =>
        projection.Roots.Any(root => root is LibraryItemNodeViewModel item && item.Id == id)
        || projection.Folders.Any(folder => folder.Items.Any(item => item.Id == id))
        || projection.DateGroups.Any(group => group.Items.Any(item => item.Id == id));

    public IEnumerable<LibraryFolderNodeViewModel> RootFolders() => Roots.OfType<LibraryFolderNodeViewModel>();

    public IEnumerable<LibraryDateGroupNodeViewModel> RootDateGroups() =>
        Roots.OfType<LibraryDateGroupNodeViewModel>();

    public LibraryFolderNodeViewModel? FindFolder(Guid folderId) =>
        RootFolders().FirstOrDefault(folder => folder.Id == folderId);

    public LibraryDateGroupNodeViewModel? FindDateGroup(LibraryDateBucket bucket) =>
        RootDateGroups().FirstOrDefault(group => group.Bucket == bucket);

    public ILibraryGroupNode? FindParentGroup(LibraryItemNodeViewModel item)
    {
        foreach (var root in Roots)
        {
            if (root is ILibraryGroupNode group && group.Items.Contains(item))
            {
                return group;
            }
        }

        return null;
    }

    public void MarkDateBucketExpanded(LibraryDateBucket bucket) => _collapsedDateBuckets.Remove(bucket);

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

            if (root is ILibraryGroupNode group)
            {
                var nested = group.Items.FirstOrDefault(node => node.Id == itemId);
                if (nested is not null)
                {
                    return nested;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Prefers a still-visible date bucket when requested, otherwise the item/folder. Callers that
    /// select a date group should also pass <paramref name="itemId"/> so a vanished bucket falls
    /// back to the opened item instead of clearing the tree selection.
    /// </summary>
    public ViewModelBase? FindSelectionTarget(
        Guid? itemId,
        Guid? folderId,
        LibraryDateBucket? dateBucket = null)
    {
        if (dateBucket is LibraryDateBucket bucket && FindDateGroup(bucket) is { } dateGroup)
        {
            return dateGroup;
        }

        return (itemId is Guid id ? FindVisibleItem(id) : null) as ViewModelBase
            ?? (folderId is Guid shownFolderId ? FindFolder(shownFolderId) : null);
    }

    /// <summary>
    /// Resolves a custom-tree <see cref="LibraryTarget"/> against the currently projected rows.
    /// A vanished date group falls back to <paramref name="fallback"/> when that is a visible custom item.
    /// </summary>
    public ViewModelBase? FindSelectionTarget(LibraryTarget target, LibraryTarget fallback = default) =>
        target.Kind switch
        {
            LibraryTargetKind.CustomItem when target.Id is Guid itemId => FindVisibleItem(itemId),
            LibraryTargetKind.Folder when target.Id is Guid folderId => FindFolder(folderId),
            LibraryTargetKind.DateGroup when target.DateBucket is LibraryDateBucket bucket =>
                FindDateGroup(bucket) as ViewModelBase
                ?? (fallback.Kind == LibraryTargetKind.CustomItem && fallback.Id is Guid openId
                    ? FindVisibleItem(openId)
                    : null),
            _ => null
        };

    /// <summary>
    /// Rows are updated in place, so the TreeView keeps its multi-selection while the primary row stays
    /// selected; mirror it (minus removed/reparented rows). A new primary row collapses selection to it.
    /// </summary>
    public IReadOnlyList<ViewModelBase> SelectionAfterProjection(
        ViewModelBase? currentPrimary,
        IReadOnlyList<ViewModelBase> currentSelection,
        ViewModelBase? target,
        IReadOnlySet<LibraryItemNodeViewModel> reparented)
    {
        if (target is not null && ReferenceEquals(currentPrimary, target))
        {
            if (target is LibraryItemNodeViewModel targetItem && reparented.Contains(targetItem))
            {
                return [targetItem];
            }

            var shown = EnumerateInDisplayOrder().ToHashSet();
            return
            [
                .. currentSelection.Where(node =>
                    shown.Contains(node)
                    && (node is not LibraryItemNodeViewModel item || !reparented.Contains(item)))
            ];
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

            if (root is ILibraryGroupNode group)
            {
                foreach (var item in group.Items)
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
