using System.Collections;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

public sealed record LibraryTreeProjectionRequest(
    IReadOnlyList<(Guid Id, string Name)> Folders,
    IReadOnlyList<LibraryItemNodeViewModel> Items,
    LibrarySortOrder SortOrder,
    string? SearchText,
    IReadOnlySet<Guid> CollapsedFolderIds,
    IReadOnlyDictionary<Guid, bool>? PreviousExpanded,
    IReadOnlySet<LibraryDateBucket>? CollapsedDateBuckets = null,
    IReadOnlyDictionary<LibraryDateBucket, bool>? PreviousDateExpanded = null,
    DateTimeOffset? Now = null,
    Func<LibraryItemNodeViewModel, bool>? ItemFilter = null);

public sealed record LibraryTreeProjectionResult(
    IReadOnlyList<ViewModelBase> Roots,
    IReadOnlyList<LibraryFolderNodeViewModel> Folders,
    IReadOnlyList<LibraryDateGroupNodeViewModel> DateGroups,
    bool IsFiltered,
    bool IsDateGrouped,
    int VisibleItemCount = 0);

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
        return MatchesTitleOrCode(item.DisplayTitle, item.SearchCode, query);
    }

    public static bool MatchesTitleOrCode(string title, string code, string searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText))
        {
            return true;
        }

        var query = searchText.Trim();
        return ContainsQuery(title, query) || ContainsQuery(code, query);
    }

    public static LibraryTreeProjectionResult BuildRoots(LibraryTreeProjectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Folders);
        ArgumentNullException.ThrowIfNull(request.Items);
        ArgumentNullException.ThrowIfNull(request.CollapsedFolderIds);

        var query = request.SearchText?.Trim() ?? string.Empty;
        var isFiltered = query.Length > 0;
        if (IsDateGroupedOrder(request.SortOrder))
        {
            return BuildDateGroupedRoots(request, query, isFiltered);
        }

        return BuildFolderRoots(request, query, isFiltered);
    }

    private static LibraryTreeProjectionResult BuildFolderRoots(
        LibraryTreeProjectionRequest request,
        string query,
        bool isFiltered)
    {
        var visibleItems = VisibleItems(request);
        var itemComparer = Comparer<LibraryItemNodeViewModel>.Create((l, r) => CompareItems(l, r, request.SortOrder));
        var folderNodes = new List<LibraryFolderNodeViewModel>();
        var visibleItemCount = 0;
        foreach (var folder in request.Folders.OrderBy(folder => folder.Name, Natural))
        {
            var folderItems = visibleItems.Where(item => item.FolderId == folder.Id);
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
                IsExpanded = isFiltered
                    || ResolveExpanded(folder.Id, request.CollapsedFolderIds, request.PreviousExpanded)
            };
            foreach (var item in sorted)
            {
                node.Items.Add(item);
            }

            visibleItemCount += sorted.Count;
            folderNodes.Add(node);
        }

        var rootItems = visibleItems
            .Where(item => item.FolderId is null)
            .Where(item => !isFiltered || MatchesSearch(item, query))
            .Order(itemComparer)
            .ToList();

        var roots = new List<ViewModelBase>(folderNodes);
        roots.AddRange(rootItems);
        visibleItemCount += rootItems.Count;
        return new LibraryTreeProjectionResult(
            roots, folderNodes, [], isFiltered, IsDateGrouped: false, visibleItemCount);
    }

    private static LibraryTreeProjectionResult BuildDateGroupedRoots(
        LibraryTreeProjectionRequest request,
        string query,
        bool isFiltered)
    {
        var visibleItems = VisibleItems(request);
        var folderNames = request.Folders.ToDictionary(folder => folder.Id, folder => folder.Name);
        var itemComparer = Comparer<LibraryItemNodeViewModel>.Create((l, r) => CompareItems(l, r, request.SortOrder));
        var matching = visibleItems.Where(item =>
            !isFiltered || MatchesSearch(item, query) || MatchesFolderQuery(item, folderNames, query));
        var sorted = matching.Order(itemComparer).ToList();
        var referenceNow = request.Now ?? DateTimeOffset.Now;
        var buckets = new Dictionary<LibraryDateBucket, List<LibraryItemNodeViewModel>>();
        foreach (var item in sorted)
        {
            var bucket = LibraryDateBucketClassifier.Classify(BucketTimestamp(item, request.SortOrder), referenceNow);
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
                    || ResolveDateExpanded(bucket, request.CollapsedDateBuckets, request.PreviousDateExpanded)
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
            IsDateGrouped: true,
            sorted.Count);
    }

    private static IReadOnlyList<LibraryItemNodeViewModel> VisibleItems(LibraryTreeProjectionRequest request) =>
        request.ItemFilter is null
            ? request.Items
            : request.Items.Where(request.ItemFilter).ToList();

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

    private static bool MatchesFolderQuery(
        LibraryItemNodeViewModel item,
        Dictionary<Guid, string> folderNames,
        string query) =>
        item.FolderId is Guid fid
        && folderNames.TryGetValue(fid, out var name)
        && ContainsQuery(name, query);
}
