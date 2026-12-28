using System.Text;
using System.Text.Json;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed class CrosswordPackageService : ICrosswordPackageService
{
    public const string FormatId = "stepindev.crossword.package";
    public const int FormatVersion = 1;

    private readonly ICrosswordRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly IJoinCodeService? _joinCodes;

    public CrosswordPackageService(
        ICrosswordRepository repository,
        TimeProvider timeProvider,
        IJoinCodeService? joinCodes = null)
    {
        _repository = repository;
        _timeProvider = timeProvider;
        _joinCodes = joinCodes;
    }

    public async Task<byte[]> Export(
        IReadOnlyList<Guid> crosswordIds,
        IReadOnlyList<string> folderNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(crosswordIds);
        ArgumentNullException.ThrowIfNull(folderNames);

        var distinctIds = crosswordIds.Distinct().ToList();
        var folderNameSet = CollectNormalizedFolderNames(folderNames);

        var folders = await _repository.ListFolders(cancellationToken);
        var folderNamesById = folders.ToDictionary(folder => folder.Id, folder => folder.Name);

        var entries = new List<CrosswordPackageEntry>(distinctIds.Count);
        foreach (var crosswordId in distinctIds)
        {
            var crossword = await _repository.GetById(crosswordId, cancellationToken)
                ?? throw new CrosswordNotFoundException(crosswordId);

            string? folderName = null;
            if (crossword.FolderId is Guid folderId && folderNamesById.TryGetValue(folderId, out var name))
            {
                folderName = name;
                folderNameSet.Add(name);
            }

            entries.Add(new CrosswordPackageEntry(
                folderName,
                crossword.Title,
                crossword.Layout.Rows,
                crossword.Layout.Columns,
                crossword.Layout.Placements,
                crossword.Layout.EntryOrder));
        }

        if (folderNameSet.Count == 0 && entries.Count == 0)
        {
            throw new InvalidCrosswordException("Нечего экспортировать.");
        }

        var document = new CrosswordPackageDocument(
            FormatId,
            FormatVersion,
            _timeProvider.GetUtcNow(),
            folderNameSet.ToList(),
            entries);

        return Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(document, CrosswordPackageJsonContext.Default.CrosswordPackageDocument));
    }

    public CrosswordPackageDocument Read(Stream packageStream)
    {
        ArgumentNullException.ThrowIfNull(packageStream);

        var document = ReadDocument(packageStream);
        ValidateDocument(document);
        return document;
    }

    public Task<PackageImportAnalysis> AnalyzeImport(
        CrosswordPackageDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ValidateDocument(document);
        return CrosswordPackageContentComparer.AnalyzeAsync(document, _repository, cancellationToken);
    }

    public async Task<CrosswordPackageImportResult> Import(
        CrosswordPackageDocument document,
        CrosswordPackageImportSelection selection,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(selection.CrosswordIndexes);
        ArgumentNullException.ThrowIfNull(selection.FolderNames);

        ValidateDocument(document);

        var crosswords = document.Crosswords ?? [];
        var choices = PackageImportCopyNamer.ResolveChoices(
            crosswords.Count,
            selection.CrosswordIndexes,
            selection.ItemChoices,
            "кроссворда",
            static message => new InvalidCrosswordException(message));

        if (choices.Count == 0 && selection.FolderNames.Count == 0)
        {
            throw new InvalidCrosswordException("Нечего импортировать.");
        }

        var folderIdsByName = await EnsureImportFolders(crosswords, choices, selection.FolderNames, cancellationToken);
        var titlesByFolder = await LoadTitlesForCopies(choices, cancellationToken);

        var importedIds = new List<Guid>(choices.Count);
        var overwrittenCount = 0;

        foreach (var choice in choices)
        {
            var entry = crosswords[choice.Index];
            if (choice.Action == PackageImportAction.Overwrite)
            {
                var targetId = choice.OverwriteTargetId!.Value;
                var existing = await _repository.GetById(targetId, cancellationToken)
                    ?? throw new CrosswordNotFoundException(targetId);
                var layout = BuildLayoutWithContext(entry);
                existing.Update(entry.Title ?? string.Empty, layout, _timeProvider.GetUtcNow());
                await _repository.SaveChanges(cancellationToken);
                overwrittenCount++;
                importedIds.Add(existing.Id);
                continue;
            }

            var folderId = ResolveFolderId(entry.FolderName, folderIdsByName);
            var title = choice.Action == PackageImportAction.AddCopy
                ? BuildCopyTitle(entry.Title, folderId, titlesByFolder)
                : entry.Title ?? string.Empty;

            var crossword = await CreateImportedCrossword(entry, title, folderId, cancellationToken);
            await _repository.Add(crossword, cancellationToken);
            importedIds.Add(crossword.Id);
        }

        var allFolderNames = folderIdsByName.Keys
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new CrosswordPackageImportResult(importedIds, allFolderNames, overwrittenCount);
    }

    private async Task<Dictionary<string, Guid>> EnsureImportFolders(
        IReadOnlyList<CrosswordPackageEntry> crosswords,
        IReadOnlyList<PackageImportItemChoice> choices,
        IReadOnlyList<string> explicitFolderNames,
        CancellationToken cancellationToken)
    {
        var folderNamesToEnsure = CollectNormalizedFolderNames(explicitFolderNames);
        foreach (var choice in choices.Where(item => item.Action != PackageImportAction.Overwrite))
        {
            var folderName = PackageImportCopyNamer.NormalizeFolderName(crosswords[choice.Index].FolderName);
            if (folderName is not null)
            {
                folderNamesToEnsure.Add(folderName);
            }
        }

        var folderIdsByName = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var folderName in folderNamesToEnsure)
        {
            folderIdsByName[folderName] = await EnsureFolder(folderName, folderIdsByName, cancellationToken);
        }

        return folderIdsByName;
    }

    private async Task<Dictionary<Guid, HashSet<string>>?> LoadTitlesForCopies(
        IReadOnlyList<PackageImportItemChoice> choices,
        CancellationToken cancellationToken)
    {
        if (!choices.Any(choice => choice.Action == PackageImportAction.AddCopy))
        {
            return null;
        }

        var library = await _repository.ListLibrary(cancellationToken);
        var titlesByFolder = new Dictionary<Guid, HashSet<string>>();
        foreach (var entry in library)
        {
            var key = entry.FolderId ?? Guid.Empty;
            if (!titlesByFolder.TryGetValue(key, out var titles))
            {
                titles = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
                titlesByFolder[key] = titles;
            }

            titles.Add(PackageImportCopyNamer.NormalizeTitle(entry.Title));
        }

        return titlesByFolder;
    }

    private string BuildCopyTitle(
        string? rawTitle,
        Guid? folderId,
        Dictionary<Guid, HashSet<string>>? titlesByFolder)
    {
        var map = titlesByFolder!;
        var key = folderId ?? Guid.Empty;
        if (!map.TryGetValue(key, out var titles))
        {
            titles = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            map[key] = titles;
        }

        return PackageImportCopyNamer.BuildCopyTitle(rawTitle, _timeProvider.GetLocalNow(), titles);
    }

    private async Task<Crossword> CreateImportedCrossword(
        CrosswordPackageEntry entry,
        string title,
        Guid? folderId,
        CancellationToken cancellationToken)
    {
        try
        {
            var layout = BuildLayout(entry);
            var code = await NextUniqueCode(cancellationToken);
            return Crossword.Create(title, folderId, layout, _timeProvider, code);
        }
        catch (InvalidCrosswordException ex)
        {
            throw WrapImportException(entry, ex);
        }
    }

    private static CrosswordLayout BuildLayoutWithContext(CrosswordPackageEntry entry)
    {
        try
        {
            return BuildLayout(entry);
        }
        catch (InvalidCrosswordException ex)
        {
            throw WrapImportException(entry, ex);
        }
    }

    private static CrosswordLayout BuildLayout(CrosswordPackageEntry entry) =>
        CrosswordLayout.FromPlacements(
            entry.Rows,
            entry.Columns,
            entry.Placements ?? [],
            entry.EntryOrder);

    private static InvalidCrosswordException WrapImportException(
        CrosswordPackageEntry entry,
        InvalidCrosswordException inner)
    {
        var displayTitle = CrosswordText.DisplayTitle(entry.Title);
        return new InvalidCrosswordException(
            $"Не удалось импортировать кроссворд «{displayTitle}»: {inner.Message}",
            inner);
    }

    private Task<string> NextUniqueCode(CancellationToken cancellationToken) =>
        _joinCodes is not null
            ? _joinCodes.GenerateUnique(cancellationToken)
            : JoinCodeService.GenerateUniqueAsync(
                _repository.IsCodeTaken,
                "Не удалось подобрать уникальный код кроссворда.",
                cancellationToken);

    private async Task<Guid> EnsureFolder(
        string name,
        Dictionary<string, Guid> cache,
        CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(name, out var cached))
        {
            return cached;
        }

        var existing = await _repository.FindFolderByName(name, cancellationToken);
        if (existing is not null)
        {
            return existing.Id;
        }

        var folder = CrosswordFolder.Create(name, _timeProvider);
        await _repository.AddFolder(folder, cancellationToken);
        return folder.Id;
    }

    private static CrosswordPackageDocument ReadDocument(Stream packageStream)
    {
        try
        {
            var json = ReadCappedUtf8(packageStream, CrosswordLimits.MaxPackageBytes);
            return JsonSerializer.Deserialize(json, CrosswordPackageJsonContext.Default.CrosswordPackageDocument)
                ?? throw new InvalidCrosswordException("Не удалось прочитать пакет кроссвордов.");
        }
        catch (Exception ex) when (ex is JsonException or DecoderFallbackException)
        {
            throw new InvalidCrosswordException("Не удалось прочитать пакет кроссвордов.", ex);
        }
    }

    private static string ReadCappedUtf8(Stream stream, int maxBytes)
    {
        using var memory = new MemoryStream(Math.Min(maxBytes, 64 * 1024));
        var buffer = new byte[8192];
        var total = 0;
        while (true)
        {
            var read = stream.Read(buffer, 0, buffer.Length);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > maxBytes)
            {
                throw new InvalidCrosswordException("Файл пакета слишком большой.");
            }

            memory.Write(buffer, 0, read);
        }

        return Encoding.UTF8.GetString(memory.ToArray());
    }

    private static void ValidateDocument(CrosswordPackageDocument document)
    {
        if (!string.Equals(document.Format, FormatId, StringComparison.Ordinal))
        {
            throw new InvalidCrosswordException("Неизвестный формат пакета кроссвордов.");
        }

        if (document.Version != FormatVersion)
        {
            throw new InvalidCrosswordException($"Неподдерживаемая версия пакета ({document.Version}).");
        }

        var folders = document.Folders ?? [];
        var crosswords = document.Crosswords ?? [];
        if (folders.Count == 0 && crosswords.Count == 0)
        {
            throw new InvalidCrosswordException("Пакет кроссвордов пуст.");
        }
    }

    private static SortedSet<string> CollectNormalizedFolderNames(IReadOnlyList<string> folderNames)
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

    private static Guid? ResolveFolderId(string? rawFolderName, Dictionary<string, Guid> folderIdsByName)
    {
        var folderName = PackageImportCopyNamer.NormalizeFolderName(rawFolderName);
        return folderName is not null ? folderIdsByName[folderName] : null;
    }
}
