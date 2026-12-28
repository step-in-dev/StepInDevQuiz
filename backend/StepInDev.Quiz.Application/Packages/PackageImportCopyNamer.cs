using System.Globalization;

namespace StepInDev.Quiz.Application;

public static class PackageImportCopyNamer
{
    private const string EmptyTitleFallback = "Без названия";

    public static string? NormalizeFolderName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        return trimmed.Length == 0 ? null : trimmed;
    }

    public static string NormalizeTitle(string? title) => title?.Trim() ?? string.Empty;

    public static string BuildCopyTitle(
        string? baseTitle,
        DateTimeOffset localNow,
        ISet<string> existingTitlesInFolder)
    {
        ArgumentNullException.ThrowIfNull(existingTitlesInFolder);

        var normalizedBase = NormalizeTitle(baseTitle);
        if (normalizedBase.Length == 0)
        {
            normalizedBase = EmptyTitleFallback;
        }

        var dateLabel = localNow.ToString("dd.MM", CultureInfo.InvariantCulture);
        var candidate = $"{normalizedBase} (импорт {dateLabel})";
        var suffix = 2;
        while (existingTitlesInFolder.Contains(candidate))
        {
            candidate = $"{normalizedBase} (импорт {dateLabel}, {suffix})";
            suffix++;
        }

        existingTitlesInFolder.Add(candidate);
        return candidate;
    }

    public static IReadOnlyList<PackageImportItemChoice> ResolveChoices(
        int itemCount,
        IReadOnlyList<int> fallbackIndexes,
        IReadOnlyList<PackageImportItemChoice>? itemChoices,
        string itemGenitive,
        Func<string, Exception> createException)
    {
        ArgumentNullException.ThrowIfNull(fallbackIndexes);
        ArgumentNullException.ThrowIfNull(createException);

        if (itemChoices is null)
        {
            var distinctIndexes = fallbackIndexes.Distinct().OrderBy(index => index).ToList();
            foreach (var index in distinctIndexes)
            {
                EnsureIndexInRange(index, itemCount, itemGenitive, createException);
            }

            return distinctIndexes
                .Select(index => new PackageImportItemChoice(index, PackageImportAction.Add))
                .ToList();
        }

        var seenIndexes = new HashSet<int>();
        var seenTargets = new HashSet<Guid>();
        var resolved = new List<PackageImportItemChoice>(itemChoices.Count);

        foreach (var choice in itemChoices)
        {
            EnsureIndexInRange(choice.Index, itemCount, itemGenitive, createException);
            if (!seenIndexes.Add(choice.Index))
            {
                throw createException($"Элемент с индексом «{choice.Index}» указан несколько раз.");
            }

            if (!Enum.IsDefined(choice.Action))
            {
                throw createException($"Неизвестное действие импорта «{choice.Action}».");
            }

            if (choice.Action == PackageImportAction.Overwrite)
            {
                if (choice.OverwriteTargetId is not Guid targetId || targetId == Guid.Empty)
                {
                    throw createException("Для замены необходимо указать существующий элемент.");
                }

                if (!seenTargets.Add(targetId))
                {
                    throw createException("Нельзя заменить один и тот же элемент несколько раз.");
                }
            }

            resolved.Add(choice);
        }

        return resolved.OrderBy(choice => choice.Index).ToList();
    }

    private static void EnsureIndexInRange(
        int index,
        int itemCount,
        string itemGenitive,
        Func<string, Exception> createException)
    {
        if (index < 0 || index >= itemCount)
        {
            throw createException($"Индекс {itemGenitive} «{index}» вне диапазона.");
        }
    }
}
