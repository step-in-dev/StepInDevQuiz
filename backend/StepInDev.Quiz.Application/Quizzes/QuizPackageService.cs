using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizPackageService : IQuizPackageService
{
    public const string FormatId = "stepindev.quiz.package";
    public const int FormatVersion = 1;
    public const string PackageEntryName = "package.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IQuizRepository _repository;
    private readonly TimeProvider _timeProvider;

    public QuizPackageService(IQuizRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<byte[]> Export(
        IReadOnlyList<Guid> quizIds,
        IReadOnlyList<string> folderNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(quizIds);
        ArgumentNullException.ThrowIfNull(folderNames);

        var distinctQuizIds = quizIds.Distinct().ToList();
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

        var entries = new List<QuizPackageEntry>(distinctQuizIds.Count);
        foreach (var quizId in distinctQuizIds)
        {
            var quiz = await _repository.GetById(quizId, cancellationToken)
                ?? throw new QuizNotFoundException(quizId);

            string? folderName = null;
            if (quiz.FolderId is Guid folderId && folderNamesById.TryGetValue(folderId, out var name))
            {
                folderName = name;
                folderNameSet.Add(name);
            }

            entries.Add(new QuizPackageEntry(
                folderName,
                quiz.Title,
                quiz.Questions
                    .OrderBy(question => question.Order)
                    .Select(ToPackageQuestion)
                    .ToList()));
        }

        if (folderNameSet.Count == 0 && entries.Count == 0)
        {
            throw new InvalidQuizException("Нечего экспортировать.");
        }

        var document = new QuizPackageDocument(
            FormatId,
            FormatVersion,
            _timeProvider.GetUtcNow(),
            folderNameSet.ToList(),
            entries);

        return ZipDocument(document);
    }

    public async Task<QuizPackageImportResult> Import(Stream packageStream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(packageStream);

        var document = ReadDocument(packageStream);
        ValidateDocument(document);

        var folderIdsByName = new Dictionary<string, Guid>(StringComparer.Ordinal);

        foreach (var folderName in document.Folders
                     .Select(NormalizeFolderName)
                     .Where(name => name is not null)
                     .Cast<string>()
                     .Distinct(StringComparer.Ordinal))
        {
            folderIdsByName[folderName] = await EnsureFolder(folderName, folderIdsByName, cancellationToken);
        }

        var importedQuizIds = new List<Guid>(document.Quizzes.Count);
        foreach (var entry in document.Quizzes)
        {
            Guid? folderId = null;
            var folderName = NormalizeFolderName(entry.FolderName);
            if (folderName is not null)
            {
                if (!folderIdsByName.TryGetValue(folderName, out var resolvedId))
                {
                    resolvedId = await EnsureFolder(folderName, folderIdsByName, cancellationToken);
                    folderIdsByName[folderName] = resolvedId;
                }

                folderId = resolvedId;
            }

            var quiz = Domain.Quizzes.Quiz.Create(_timeProvider, folderId);
            quiz.ReplaceContent(
                entry.Title ?? string.Empty,
                ToQuestions(entry.Questions),
                _timeProvider.GetUtcNow());
            await _repository.Add(quiz, cancellationToken);
            importedQuizIds.Add(quiz.Id);
        }

        var allFolderNames = folderIdsByName.Keys
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new QuizPackageImportResult(importedQuizIds, allFolderNames);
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

        var folder = QuizFolder.Create(name, _timeProvider);
        await _repository.AddFolder(folder, cancellationToken);
        return folder.Id;
    }

    private static QuizPackageQuestion ToPackageQuestion(Question question)
    {
        return new QuizPackageQuestion(
            question.Prompt,
            question.Type,
            question.AcceptedAnswer,
            question.Choices
                .OrderBy(choice => choice.Order)
                .Select(choice => new QuizPackageChoice(choice.Text, choice.IsCorrect, choice.Match))
                .ToList());
    }

    private static List<Question> ToQuestions(IReadOnlyList<QuizPackageQuestion>? drafts)
    {
        if (drafts is null || drafts.Count == 0)
        {
            return [];
        }

        return drafts
            .Select(draft => Question.Create(
                Guid.NewGuid(),
                draft.Prompt ?? string.Empty,
                draft.Type,
                draft.AcceptedAnswer ?? string.Empty,
                (draft.Choices ?? [])
                    .Select(choice => Choice.Create(
                        Guid.NewGuid(),
                        choice.Text ?? string.Empty,
                        choice.IsCorrect,
                        choice.Match ?? string.Empty))
                    .ToList()))
            .ToList();
    }

    private static byte[] ZipDocument(QuizPackageDocument document)
    {
        var json = JsonSerializer.Serialize(document, JsonOptions);
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(PackageEntryName, CompressionLevel.Optimal);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write(json);
        }

        return memory.ToArray();
    }

    private static QuizPackageDocument ReadDocument(Stream packageStream)
    {
        try
        {
            using var archive = new ZipArchive(packageStream, ZipArchiveMode.Read, leaveOpen: true);
            var entry = archive.GetEntry(PackageEntryName)
                ?? throw new InvalidQuizException("В пакете нет файла package.json.");

            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
            var json = reader.ReadToEnd();
            var document = JsonSerializer.Deserialize<QuizPackageDocument>(json, JsonOptions);
            return document ?? throw new InvalidQuizException("Не удалось прочитать пакет тестов.");
        }
        catch (InvalidQuizException)
        {
            throw;
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidQuizException("Файл не является пакетом тестов.", ex);
        }
        catch (JsonException ex)
        {
            throw new InvalidQuizException("Не удалось прочитать пакет тестов.", ex);
        }
    }

    private static void ValidateDocument(QuizPackageDocument document)
    {
        if (!string.Equals(document.Format, FormatId, StringComparison.Ordinal))
        {
            throw new InvalidQuizException("Неизвестный формат пакета тестов.");
        }

        if (document.Version != FormatVersion)
        {
            throw new InvalidQuizException($"Неподдерживаемая версия пакета ({document.Version}).");
        }

        var folders = document.Folders ?? [];
        var quizzes = document.Quizzes ?? [];
        if (folders.Count == 0 && quizzes.Count == 0)
        {
            throw new InvalidQuizException("Пакет тестов пуст.");
        }
    }

    private static string? NormalizeFolderName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        return trimmed.Length == 0 ? null : trimmed;
    }
}
