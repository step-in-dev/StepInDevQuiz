namespace StepInDev.Quiz.Application;

internal static class PackageImportMatching
{
    public static SortedSet<string> CollectNormalizedFolderNames(IReadOnlyList<string> folderNames)
    {
        var result = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in folderNames)
        {
            var normalized = PackageImportCopyNamer.NormalizeFolderName(name);
            if (normalized is not null)
            {
                result.Add(normalized);
            }
        }

        return result;
    }

    public static Guid? ResolveFolderId(string? rawFolderName, Dictionary<string, Guid> folderIdsByName)
    {
        var folderName = PackageImportCopyNamer.NormalizeFolderName(rawFolderName);
        return folderName is not null ? folderIdsByName[folderName] : null;
    }

    public static Dictionary<Guid, Dictionary<string, List<TEntry>>> GroupByFolderAndTitle<TEntry>(
        IReadOnlyList<TEntry> library,
        Func<TEntry, Guid?> getFolderId,
        Func<TEntry, string?> getTitle)
    {
        var grouped = new Dictionary<Guid, Dictionary<string, List<TEntry>>>();
        foreach (var entry in library)
        {
            var folderKey = getFolderId(entry) ?? Guid.Empty;
            if (!grouped.TryGetValue(folderKey, out var byTitle))
            {
                byTitle = new Dictionary<string, List<TEntry>>(StringComparer.CurrentCultureIgnoreCase);
                grouped[folderKey] = byTitle;
            }

            var titleKey = PackageImportCopyNamer.NormalizeTitle(getTitle(entry));
            if (!byTitle.TryGetValue(titleKey, out var list))
            {
                list = [];
                byTitle[titleKey] = list;
            }

            list.Add(entry);
        }

        return grouped;
    }

    public static void AddTitle(
        Dictionary<Guid, HashSet<string>> titlesByFolder,
        Guid? folderId,
        string? rawTitle)
    {
        var key = folderId ?? Guid.Empty;
        if (!titlesByFolder.TryGetValue(key, out var titles))
        {
            titles = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            titlesByFolder[key] = titles;
        }

        titles.Add(PackageImportCopyNamer.NormalizeTitle(rawTitle));
    }

    public static string BuildCopyTitle(
        Dictionary<Guid, HashSet<string>> titlesByFolder,
        Guid? folderId,
        string? rawTitle,
        DateTimeOffset localNow)
    {
        var key = folderId ?? Guid.Empty;
        if (!titlesByFolder.TryGetValue(key, out var titles))
        {
            titles = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            titlesByFolder[key] = titles;
        }

        return PackageImportCopyNamer.BuildCopyTitle(rawTitle, localNow, titles);
    }
}
