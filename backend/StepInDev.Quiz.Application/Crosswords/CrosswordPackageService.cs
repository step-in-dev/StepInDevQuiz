using System.Text;
using System.Text.Json;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;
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
        var folderNameSet = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in folderNames)
        {
            var normalized = NormalizeFolderName(name);
            if (normalized is not null)
            {
                folderNameSet.Add(normalized);
            }
        }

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
        var indexes = selection.CrosswordIndexes.Distinct().OrderBy(index => index).ToList();
        if (indexes.Count == 0 && selection.FolderNames.Count == 0)
        {
            throw new InvalidCrosswordException("Нечего импортировать.");
        }

        foreach (var index in indexes)
        {
            if (index < 0 || index >= crosswords.Count)
            {
                throw new InvalidCrosswordException($"Индекс кроссворда «{index}» вне диапазона.");
            }
        }

        var folderNamesToEnsure = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in selection.FolderNames)
        {
            var normalized = NormalizeFolderName(name);
            if (normalized is not null)
            {
                folderNamesToEnsure.Add(normalized);
            }
        }

        foreach (var index in indexes)
        {
            var folderName = NormalizeFolderName(crosswords[index].FolderName);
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

        var importedIds = new List<Guid>(indexes.Count);
        foreach (var index in indexes)
        {
            var entry = crosswords[index];
            Guid? folderId = null;
            var folderName = NormalizeFolderName(entry.FolderName);
            if (folderName is not null)
            {
                folderId = folderIdsByName[folderName];
            }

            Crossword crossword;
            try
            {
                var layout = CrosswordLayout.FromPlacements(
                    entry.Rows,
                    entry.Columns,
                    entry.Placements ?? [],
                    entry.EntryOrder);
                var code = await NextUniqueCode(cancellationToken);
                crossword = Crossword.Create(entry.Title ?? string.Empty, folderId, layout, _timeProvider, code);
            }
            catch (InvalidCrosswordException ex)
            {
                var displayTitle = CrosswordText.DisplayTitle(entry.Title);
                throw new InvalidCrosswordException(
                    $"Не удалось импортировать кроссворд «{displayTitle}»: {ex.Message}",
                    ex);
            }

            await _repository.Add(crossword, cancellationToken);
            importedIds.Add(crossword.Id);
        }

        var allFolderNames = folderIdsByName.Keys
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new CrosswordPackageImportResult(importedIds, allFolderNames);
    }

    private async Task<string> NextUniqueCode(CancellationToken cancellationToken)
    {
        if (_joinCodes is not null)
        {
            return await _joinCodes.GenerateUnique(cancellationToken: cancellationToken);
        }

        for (var attempt = 0; attempt < 16; attempt++)
        {
            var code = JoinCode.Generate();
            if (!await _repository.IsCodeTaken(code, exceptCrosswordId: null, cancellationToken)
                && !BuiltInTypingCodes.IsTaken(code))
            {
                return code;
            }
        }

        throw new InvalidOperationException("Не удалось подобрать уникальный код кроссворда.");
    }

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

    private static string? NormalizeFolderName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        return trimmed.Length == 0 ? null : trimmed;
    }
}
