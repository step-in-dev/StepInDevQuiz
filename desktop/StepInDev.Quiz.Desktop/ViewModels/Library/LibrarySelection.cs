namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>
/// Resolves a multi-selection in the library tree into delete, export, and create targets.
/// </summary>
public static class LibrarySelection
{
    public static (IReadOnlyList<Guid> FolderIds, IReadOnlyList<Guid> ItemIds) ResolveDeleteSet(
        IReadOnlyList<ViewModelBase> selected,
        LibraryTreeState tree)
    {
        var folderIds = new HashSet<Guid>();
        var itemIds = new HashSet<Guid>();

        foreach (var node in selected)
        {
            switch (node)
            {
                case LibraryFolderNodeViewModel folder:
                    folderIds.Add(folder.Id);
                    break;
                case LibraryItemNodeViewModel item:
                    itemIds.Add(item.Id);
                    break;
            }
        }

        itemIds.RemoveWhere(itemId =>
        {
            var node = tree.FindItem(itemId);
            return node?.FolderId is Guid folderId && folderIds.Contains(folderId);
        });

        return (folderIds.ToList(), itemIds.ToList());
    }

    public static List<Guid> CollectDeletedItemIds(
        IReadOnlyList<Guid> folderIds,
        IReadOnlyList<Guid> itemIds,
        LibraryTreeState tree)
    {
        var ids = new HashSet<Guid>(itemIds);
        foreach (var folderId in folderIds)
        {
            var folder = tree.FindFolder(folderId);
            if (folder is null)
            {
                continue;
            }

            foreach (var item in tree.ItemsInFolder(folder))
            {
                ids.Add(item.Id);
            }
        }

        return ids.ToList();
    }

    public static bool IsItemInDeletedFolder(Guid itemId, IReadOnlyList<Guid> folderIds, LibraryTreeState tree)
    {
        if (folderIds.Count == 0)
        {
            return false;
        }

        var node = tree.FindItem(itemId);
        return node?.FolderId is Guid folderId && folderIds.Contains(folderId);
    }

    public static string BuildDeleteConfirmMessage(
        IReadOnlyList<ViewModelBase> selected,
        string itemKindSingular,
        string itemKindPlural)
    {
        var actionable = ActionableNodes(selected);
        if (actionable.Count == 1 && actionable[0] is LibraryFolderNodeViewModel folder)
        {
            return $"Удалить папку «{folder.Name}» и все {itemKindPlural} в ней?";
        }

        if (actionable.Count == 1 && actionable[0] is LibraryItemNodeViewModel item)
        {
            return $"Удалить {itemKindSingular} «{item.DisplayTitle}»?";
        }

        return $"Удалить выбранные элементы? Папки и {itemKindPlural} будут удалены безвозвратно.";
    }

    public static Guid? ResolveTargetFolderId(IReadOnlyList<ViewModelBase> selected, LibraryTreeState tree)
    {
        if (selected.Count == 0)
        {
            return null;
        }

        var selectedSet = selected.ToHashSet();
        var lowest = tree.EnumerateInDisplayOrder().LastOrDefault(selectedSet.Contains);

        // Ignore stale selection left over after tree rebuild/delete (nodes no longer in the tree).
        return lowest switch
        {
            LibraryFolderNodeViewModel folder => folder.Id,
            LibraryItemNodeViewModel item => item.FolderId,
            _ => null
        };
    }

    public static (IReadOnlyList<Guid> ItemIds, IReadOnlyList<string> FolderNames) ResolveExportSet(
        IReadOnlyList<ViewModelBase> selected,
        LibraryTreeState tree)
    {
        var itemIds = new HashSet<Guid>();
        var folderNames = new List<string>();

        foreach (var node in selected)
        {
            switch (node)
            {
                case LibraryItemNodeViewModel item:
                    itemIds.Add(item.Id);
                    break;
                case LibraryFolderNodeViewModel folder:
                    folderNames.Add(folder.Name);
                    foreach (var nested in tree.ItemsInFolder(folder))
                    {
                        itemIds.Add(nested.Id);
                    }

                    break;
            }
        }

        return (itemIds.ToList(), folderNames.Distinct(StringComparer.Ordinal).ToList());
    }

    public static string SuggestExportFileName(
        IReadOnlyList<ViewModelBase> selected,
        string itemFallback,
        string extension,
        string multiDefaultName)
    {
        var actionable = ActionableNodes(selected);
        if (actionable.Count == 1 && actionable[0] is LibraryItemNodeViewModel item)
        {
            return SanitizeFileName(item.DisplayTitle, itemFallback) + extension;
        }

        if (actionable.Count == 1 && actionable[0] is LibraryFolderNodeViewModel folder)
        {
            return SanitizeFileName(folder.Name, itemFallback) + extension;
        }

        return multiDefaultName;
    }

    public static string SanitizeFileName(string name, string fallback)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }

    /// <summary>Folders and items only — virtual date groups are never deleted or exported.</summary>
    private static List<ViewModelBase> ActionableNodes(IReadOnlyList<ViewModelBase> selected) =>
        selected.Where(node => node is LibraryFolderNodeViewModel or LibraryItemNodeViewModel).ToList();
}
