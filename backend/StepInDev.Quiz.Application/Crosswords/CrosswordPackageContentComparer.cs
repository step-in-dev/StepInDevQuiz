using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

internal static class CrosswordPackageContentComparer
{
    public static async Task<PackageImportAnalysis> AnalyzeAsync(
        CrosswordPackageDocument document,
        ICrosswordRepository repository,
        CancellationToken cancellationToken)
    {
        var folders = await repository.ListFolders(cancellationToken);
        var library = await repository.ListLibrary(cancellationToken);

        var existingFolderNames = new HashSet<string>(
            folders.Select(folder => folder.Name),
            StringComparer.Ordinal);
        var folderIdsByName = folders.ToDictionary(folder => folder.Name, folder => folder.Id, StringComparer.Ordinal);
        var byFolderAndTitle = GroupLibraryEntries(library);
        var loadedById = new Dictionary<Guid, Crossword>();

        var crosswords = document.Crosswords ?? [];
        var results = new List<PackageImportEntryAnalysis>(crosswords.Count);

        for (var index = 0; index < crosswords.Count; index++)
        {
            var entry = crosswords[index];
            var analysis = await AnalyzeEntryAsync(
                index,
                entry,
                folderIdsByName,
                byFolderAndTitle,
                loadedById,
                repository,
                cancellationToken);
            results.Add(analysis);
        }

        return new PackageImportAnalysis(results, existingFolderNames);
    }

    private static async Task<PackageImportEntryAnalysis> AnalyzeEntryAsync(
        int index,
        CrosswordPackageEntry entry,
        Dictionary<string, Guid> folderIdsByName,
        Dictionary<Guid, Dictionary<string, List<CrosswordLibraryEntry>>> byFolderAndTitle,
        Dictionary<Guid, Crossword> loadedById,
        ICrosswordRepository repository,
        CancellationToken cancellationToken)
    {
        var folderName = PackageImportCopyNamer.NormalizeFolderName(entry.FolderName);
        var folderKey = Guid.Empty;
        if (folderName is not null && !folderIdsByName.TryGetValue(folderName, out folderKey))
        {
            return new PackageImportEntryAnalysis(index, PackageImportMatchStatus.New);
        }

        var titleKey = PackageImportCopyNamer.NormalizeTitle(entry.Title);
        if (!byFolderAndTitle.TryGetValue(folderKey, out var byTitle)
            || !byTitle.TryGetValue(titleKey, out var candidates)
            || candidates.Count == 0)
        {
            return new PackageImportEntryAnalysis(index, PackageImportMatchStatus.New);
        }

        var incomingLayout = TryBuildLayout(entry);
        if (incomingLayout is not null
            && await HasIdenticalMatchAsync(candidates, entry.Title, incomingLayout, loadedById, repository, cancellationToken))
        {
            return new PackageImportEntryAnalysis(index, PackageImportMatchStatus.Identical);
        }

        if (candidates.Count == 1)
        {
            return new PackageImportEntryAnalysis(
                index,
                PackageImportMatchStatus.Changed,
                OverwriteTargetId: candidates[0].Id);
        }

        // Multiple existing crosswords in the same folder share this title and none matches content.
        return new PackageImportEntryAnalysis(index, PackageImportMatchStatus.Changed);
    }

    private static async Task<bool> HasIdenticalMatchAsync(
        IReadOnlyList<CrosswordLibraryEntry> candidates,
        string? incomingTitle,
        CrosswordLayout incomingLayout,
        Dictionary<Guid, Crossword> loadedById,
        ICrosswordRepository repository,
        CancellationToken cancellationToken)
    {
        foreach (var candidateId in candidates.Select(candidate => candidate.Id))
        {
            if (!loadedById.TryGetValue(candidateId, out var existing))
            {
                var loaded = await repository.GetById(candidateId, cancellationToken);
                if (loaded is null)
                {
                    continue;
                }

                existing = loaded;
                loadedById[candidateId] = existing;
            }

            if (ContentEquals(existing, incomingTitle, incomingLayout))
            {
                return true;
            }
        }

        return false;
    }

    private static CrosswordLayout? TryBuildLayout(CrosswordPackageEntry entry)
    {
        try
        {
            return CrosswordLayout.FromPlacements(
                entry.Rows,
                entry.Columns,
                entry.Placements ?? [],
                entry.EntryOrder);
        }
        catch (InvalidCrosswordException)
        {
            return null;
        }
    }

    private static bool ContentEquals(Crossword existing, string? incomingTitle, CrosswordLayout incomingLayout)
    {
        if (!string.Equals(
                PackageImportCopyNamer.NormalizeTitle(existing.Title),
                PackageImportCopyNamer.NormalizeTitle(incomingTitle),
                StringComparison.Ordinal))
        {
            return false;
        }

        var left = existing.Layout;
        return left.Rows == incomingLayout.Rows
               && left.Columns == incomingLayout.Columns
               && left.Placements.SequenceEqual(incomingLayout.Placements)
               && left.EntryOrder.SequenceEqual(incomingLayout.EntryOrder, StringComparer.Ordinal);
    }

    private static Dictionary<Guid, Dictionary<string, List<CrosswordLibraryEntry>>> GroupLibraryEntries(
        IReadOnlyList<CrosswordLibraryEntry> library)
    {
        var grouped = new Dictionary<Guid, Dictionary<string, List<CrosswordLibraryEntry>>>();
        foreach (var entry in library)
        {
            var folderKey = entry.FolderId ?? Guid.Empty;
            if (!grouped.TryGetValue(folderKey, out var byTitle))
            {
                byTitle = new Dictionary<string, List<CrosswordLibraryEntry>>(StringComparer.CurrentCultureIgnoreCase);
                grouped[folderKey] = byTitle;
            }

            var titleKey = PackageImportCopyNamer.NormalizeTitle(entry.Title);
            if (!byTitle.TryGetValue(titleKey, out var list))
            {
                list = [];
                byTitle[titleKey] = list;
            }

            list.Add(entry);
        }

        return grouped;
    }
}
