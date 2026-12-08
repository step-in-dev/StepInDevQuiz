using System.Collections;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record LibraryTreeProjectionResult(
    IReadOnlyList<ViewModelBase> Roots,
    IReadOnlyList<LibraryFolderNodeViewModel> Folders,
    IReadOnlyList<LibraryDateGroupNodeViewModel> DateGroups,
    bool IsFiltered,
    bool IsDateGrouped);

/// <summary>
/// Builds library tree roots from a cached snapshot: natural folder order, item sort order,
/// and search filtering (title, join code, or folder name).
/// </summary>
public static class LibraryTreeProjection
{
    private static readonly NaturalStringComparer Natural = NaturalStringComparer.CurrentCultureIgnoreCase;

    public static bool IsDateGroupedOrder(LibrarySortOrder sortOrder) => sortOrder != LibrarySortOrder.Title;

    public static int CompareFolders(string left, string right) => Natural.Compare(left, right);

    /// <summary>
    /// Where <paramref name="node"/> must move in a sorted sibling list (folders first, then items),
    /// or <see langword="null"/> when it is absent or already in place.
    /// </summary>
    public static (int From, int To)? SortedMove(IList list, LibraryItemNodeViewModel node, LibrarySortOrder sortOrder)
    {
        var from = list.IndexOf(node);
        if (from < 0)
        {
            return null;
        }

        var siblings = list.Cast<object>().ToList();
        var to = siblings.Count(sibling => sibling is LibraryFolderNodeViewModel)
            + siblings.OfType<LibraryItemNodeViewModel>()
                .Count(other => !ReferenceEquals(other, node) && CompareItems(other, node, sortOrder) < 0);
        return to == from ? null : (from, to);
    }

    public static int CompareItems(
        LibraryItemNodeViewModel left,
        LibraryItemNodeViewModel right,
        LibrarySortOrder sortOrder)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        var cmp = sortOrder switch
        {
            LibrarySortOrder.UpdatedNewest => right.UpdatedAt.CompareTo(left.UpdatedAt),
            LibrarySortOrder.LastAttemptNewest => CompareByActivity(left, right),
            _ => 0
        };
        if (cmp != 0)
        {
            return cmp;
        }

        var titleCmp = Natural.Compare(left.DisplayTitle, right.DisplayTitle);
        return titleCmp != 0 ? titleCmp : left.Id.CompareTo(right.Id);
    }

    public static bool MatchesSearch(LibraryItemNodeViewModel item, string query)
    {
        ArgumentNullException.ThrowIfNull(item);
        return ContainsQuery(item.DisplayTitle, query) || ContainsQuery(item.SearchCode, query);
    }

    public static LibraryTreeProjectionResult BuildRoots(
        IReadOnlyList<(Guid Id, string Name)> folders,
        IReadOnlyList<LibraryItemNodeViewModel> items,
        LibrarySortOrder sortOrder,
        string? searchText,
        IReadOnlySet<Guid> collapsedFolderIds,
        IReadOnlyDictionary<Guid, bool>? previousExpanded,
        IReadOnlySet<LibraryDateBucket>? collapsedDateBuckets = null,
        IReadOnlyDictionary<LibraryDateBucket, bool>? previousDateExpanded = null,
        DateTimeOffset? now = null)
    {
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(collapsedFolderIds);

        var query = searchText?.Trim() ?? string.Empty;
        var isFiltered = query.Length > 0;
        if (IsDateGroupedOrder(sortOrder))
        {
            return BuildDateGroupedRoots(
                folders, items, sortOrder, query, isFiltered, collapsedDateBuckets, previousDateExpanded, now);
        }

        return BuildFolderRoots(folders, items, sortOrder, query, isFiltered, collapsedFolderIds, previousExpanded);
    }

    private static LibraryTreeProjectionResult BuildFolderRoots(
        IReadOnlyList<(Guid Id, string Name)> folders,
        IReadOnlyList<LibraryItemNodeViewModel> items,
        LibrarySortOrder sortOrder,
        string query,
        bool isFiltered,
        IReadOnlySet<Guid> collapsedFolderIds,
        IReadOnlyDictionary<Guid, bool>? previousExpanded)
    {
        var itemComparer = Comparer<LibraryItemNodeViewModel>.Create((l, r) => CompareItems(l, r, sortOrder));
        var folderNodes = new List<LibraryFolderNodeViewModel>();
        foreach (var folder in folders.OrderBy(folder => folder.Name, Natural))
        {
            var folderItems = items.Where(item => item.FolderId == folder.Id);
            if (isFiltered && !ContainsQuery(folder.Name, query))
            {
                folderItems = folderItems.Where(item => MatchesSearch(item, query));
            }

            var sorted = folderItems.Order(itemComparer).ToList();
            if (isFiltered && sorted.Count == 0 && !ContainsQuery(folder.Name, query))
            {
                continue;
            }

            var node = new LibraryFolderNodeViewModel(folder.Id, folder.Name)
            {
                IsExpanded = isFiltered || ResolveExpanded(folder.Id, collapsedFolderIds, previousExpanded)
            };
            foreach (var item in sorted)
            {
                node.Items.Add(item);
            }

            folderNodes.Add(node);
        }

        var rootItems = items
            .Where(item => item.FolderId is null)
            .Where(item => !isFiltered || MatchesSearch(item, query))
            .Order(itemComparer);

        var roots = new List<ViewModelBase>(folderNodes);
        roots.AddRange(rootItems);
        return new LibraryTreeProjectionResult(roots, folderNodes, [], isFiltered, IsDateGrouped: false);
    }

    private static LibraryTreeProjectionResult BuildDateGroupedRoots(
        IReadOnlyList<(Guid Id, string Name)> folders,
        IReadOnlyList<LibraryItemNodeViewModel> items,
        LibrarySortOrder sortOrder,
        string query,
        bool isFiltered,
        IReadOnlySet<LibraryDateBucket>? collapsedDateBuckets,
        IReadOnlyDictionary<LibraryDateBucket, bool>? previousDateExpanded,
        DateTimeOffset? now)
    {
        var folderNames = folders.ToDictionary(folder => folder.Id, folder => folder.Name);
        var itemComparer = Comparer<LibraryItemNodeViewModel>.Create((l, r) => CompareItems(l, r, sortOrder));
        var matching = items.Where(item =>
            !isFiltered
            || MatchesSearch(item, query)
            || (item.FolderId is Guid fid
                && folderNames.TryGetValue(fid, out var name)
                && ContainsQuery(name, query)));
        var sorted = matching.Order(itemComparer).ToList();
        var referenceNow = now ?? DateTimeOffset.Now;
        var buckets = new Dictionary<LibraryDateBucket, List<LibraryItemNodeViewModel>>();
        foreach (var item in sorted)
        {
            var bucket = LibraryDateBucketClassifier.Classify(BucketTimestamp(item, sortOrder), referenceNow);
            if (!buckets.TryGetValue(bucket, out var list))
            {
                list = [];
                buckets[bucket] = list;
            }

            list.Add(item);
        }

        var dateGroups = new List<LibraryDateGroupNodeViewModel>();
        foreach (var bucket in Enum.GetValues<LibraryDateBucket>())
        {
            if (!buckets.TryGetValue(bucket, out var bucketItems) || bucketItems.Count == 0)
            {
                continue;
            }

            var node = new LibraryDateGroupNodeViewModel(bucket)
            {
                IsExpanded = isFiltered
                    || ResolveDateExpanded(bucket, collapsedDateBuckets, previousDateExpanded)
            };
            foreach (var item in bucketItems)
            {
                node.Items.Add(item);
            }

            dateGroups.Add(node);
        }

        return new LibraryTreeProjectionResult(
            dateGroups.Cast<ViewModelBase>().ToList(),
            [],
            dateGroups,
            isFiltered,
            IsDateGrouped: true);
    }

    private static DateTimeOffset? BucketTimestamp(LibraryItemNodeViewModel item, LibrarySortOrder sortOrder) =>
        sortOrder == LibrarySortOrder.LastAttemptNewest ? item.SortActivityAt : item.UpdatedAt;

    private static int CompareByActivity(LibraryItemNodeViewModel left, LibraryItemNodeViewModel right)
    {
        if (left.SortActivityAt is DateTimeOffset leftAt && right.SortActivityAt is DateTimeOffset rightAt)
        {
            var activityCmp = rightAt.CompareTo(leftAt);
            if (activityCmp != 0)
            {
                return activityCmp;
            }
        }
        else if (left.SortActivityAt.HasValue != right.SortActivityAt.HasValue)
        {
            return left.SortActivityAt.HasValue ? -1 : 1;
        }

        return right.UpdatedAt.CompareTo(left.UpdatedAt);
    }

    private static bool ResolveExpanded(
        Guid folderId,
        IReadOnlySet<Guid> collapsedFolderIds,
        IReadOnlyDictionary<Guid, bool>? previousExpanded) =>
        previousExpanded is not null && previousExpanded.TryGetValue(folderId, out var wasExpanded)
            ? wasExpanded
            : !collapsedFolderIds.Contains(folderId);

    private static bool ResolveDateExpanded(
        LibraryDateBucket bucket,
        IReadOnlySet<LibraryDateBucket>? collapsedDateBuckets,
        IReadOnlyDictionary<LibraryDateBucket, bool>? previousDateExpanded) =>
        previousDateExpanded is not null && previousDateExpanded.TryGetValue(bucket, out var wasExpanded)
            ? wasExpanded
            : collapsedDateBuckets is null || !collapsedDateBuckets.Contains(bucket);

    private static bool ContainsQuery(string? text, string query) =>
        !string.IsNullOrEmpty(text) && text.Contains(query, StringComparison.CurrentCultureIgnoreCase);
}
