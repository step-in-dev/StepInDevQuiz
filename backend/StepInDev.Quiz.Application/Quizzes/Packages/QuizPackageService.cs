using System.IO.Compression;
using System.Text;
using System.Text.Json;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizPackageService : IQuizPackageService
{
    public const string FormatId = "stepindev.quiz.package";
    public const int FormatVersion = 2;
    public const int MinSupportedFormatVersion = 1;
    public const string PackageEntryName = "package.json";
    public const string ImagesFolderPrefix = "images/";

    private readonly IQuizRepository _repository;
    private readonly IQuizImageRepository _images;
    private readonly IMarkScaleRepository _markScales;
    private readonly INewQuizDefaultsStore _newQuizDefaults;
    private readonly TimeProvider _timeProvider;
    private readonly IJoinCodeService? _joinCodes;

    public QuizPackageService(
        IQuizRepository repository,
        IQuizImageRepository images,
        IMarkScaleRepository markScales,
        INewQuizDefaultsStore newQuizDefaults,
        TimeProvider timeProvider,
        IJoinCodeService? joinCodes = null)
    {
        _repository = repository;
        _images = images;
        _markScales = markScales;
        _newQuizDefaults = newQuizDefaults;
        _timeProvider = timeProvider;
        _joinCodes = joinCodes;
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
        var packageImages = new Dictionary<string, byte[]>(StringComparer.Ordinal);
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

            var questions = new List<QuizPackageQuestion>();
            foreach (var question in quiz.Questions.OrderBy(item => item.Order))
            {
                string? imagePath = null;
                if (!string.IsNullOrWhiteSpace(question.ImageId))
                {
                    var image = await _images.GetById(question.ImageId, cancellationToken)
                        ?? throw new InvalidQuizException(
                            $"Изображение вопроса не найдено («{question.ImageId}»).");
                    imagePath = PackageImagePath(image);
                    packageImages.TryAdd(imagePath, image.Data);
                }

                questions.Add(ToPackageQuestion(question, imagePath));
            }

            entries.Add(new QuizPackageEntry(folderName, quiz.Title, questions));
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
            entries)
        {
            Images = packageImages
        };

        return ZipDocument(document);
    }

    public QuizPackageDocument Read(Stream packageStream)
    {
        ArgumentNullException.ThrowIfNull(packageStream);

        var document = ReadDocument(packageStream);
        ValidateDocument(document);
        return document;
    }

    public async Task<QuizPackageImportResult> Import(
        QuizPackageDocument document,
        QuizPackageImportSelection selection,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(selection.QuizIndexes);
        ArgumentNullException.ThrowIfNull(selection.FolderNames);

        ValidateDocument(document);

        var quizzes = document.Quizzes ?? [];
        var indexes = selection.QuizIndexes.Distinct().OrderBy(index => index).ToList();
        if (indexes.Count == 0 && selection.FolderNames.Count == 0)
        {
            throw new InvalidQuizException("Нечего импортировать.");
        }

        foreach (var index in indexes)
        {
            if (index < 0 || index >= quizzes.Count)
            {
                throw new InvalidQuizException($"Индекс теста «{index}» вне диапазона.");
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
            var folderName = NormalizeFolderName(quizzes[index].FolderName);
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

        var defaults = (await _newQuizDefaults.Load(cancellationToken)).Normalized();
        var markScaleId = await _markScales.GetDefaultId(cancellationToken);
        var importedQuizIds = new List<Guid>(indexes.Count);
        foreach (var index in indexes)
        {
            var entry = quizzes[index];
            Guid? folderId = null;
            var folderName = NormalizeFolderName(entry.FolderName);
            if (folderName is not null)
            {
                folderId = folderIdsByName[folderName];
            }

            var questions = await ToQuestions(entry.Questions, document.Images, cancellationToken);
            var code = await NextUniqueCode(cancellationToken);
            var quiz = Domain.Quizzes.Quiz.Create(
                _timeProvider,
                folderId,
                defaults.Mode,
                defaults.TimeLimitMinutes,
                markScaleId,
                defaults.QuestionShuffle,
                code);
            quiz.ReplaceContent(
                entry.Title ?? string.Empty,
                questions,
                _timeProvider.GetUtcNow());
            await _repository.Add(quiz, cancellationToken);
            importedQuizIds.Add(quiz.Id);
        }

        var allFolderNames = folderIdsByName.Keys
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new QuizPackageImportResult(importedQuizIds, allFolderNames);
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
            if (!await _repository.IsCodeTaken(code, exceptQuizId: null, cancellationToken)
                && !BuiltInTypingCodes.IsTaken(code))
            {
                return code;
            }
        }

        throw new InvalidOperationException("Не удалось подобрать уникальный код теста.");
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

    private static QuizPackageQuestion ToPackageQuestion(Question question, string? imagePath)
    {
        return new QuizPackageQuestion(
            question.Prompt,
            question.Type,
            question.AcceptedAnswer,
            question.Choices
                .OrderBy(choice => choice.Order)
                .Select(choice => new QuizPackageChoice(choice.Text, choice.IsCorrect, choice.Match))
                .ToList(),
            question.Points,
            imagePath,
            question.OpenTextRule?.NormalizeForStorage());
    }

    private async Task<List<Question>> ToQuestions(
        IReadOnlyList<QuizPackageQuestion>? questions,
        IReadOnlyDictionary<string, byte[]> images,
        CancellationToken cancellationToken)
    {
        if (questions is null || questions.Count == 0)
        {
            return [];
        }

        var result = new List<Question>(questions.Count);
        foreach (var content in questions)
        {
            string? imageId = null;
            if (!string.IsNullOrWhiteSpace(content.Image))
            {
                if (!images.TryGetValue(content.Image, out var bytes))
                {
                    throw new InvalidQuizException($"В пакете нет изображения «{content.Image}».");
                }

                var image = QuizImage.Create(bytes, _timeProvider.GetUtcNow());
                await _images.AddIfMissing(image, cancellationToken);
                imageId = image.Id;
            }

            result.Add(Question.Create(
                Guid.NewGuid(),
                content.Prompt ?? string.Empty,
                content.Type,
                content.AcceptedAnswer ?? string.Empty,
                (content.Choices ?? [])
                    .Select(choice => Choice.Create(
                        Guid.NewGuid(),
                        choice.Text ?? string.Empty,
                        choice.IsCorrect,
                        choice.Match ?? string.Empty))
                    .ToList(),
                new QuestionOptions(
                    QuizLimits.NormalizeQuestionPoints(content.Points),
                    imageId,
                    content.OpenTextRule)));
        }

        return result;
    }

    private static string PackageImagePath(QuizImage image)
    {
        return $"{ImagesFolderPrefix}{image.Id}.{QuizImage.FileExtension(image.ContentType)}";
    }

    private static byte[] ZipDocument(QuizPackageDocument document)
    {
        var json = JsonSerializer.Serialize(document, QuizPackageJsonContext.Default.QuizPackageDocument);
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(PackageEntryName, CompressionLevel.Optimal);
            using (var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                writer.Write(json);
            }

            foreach (var (path, data) in document.Images.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                var imageEntry = archive.CreateEntry(path, CompressionLevel.Optimal);
                using var stream = imageEntry.Open();
                stream.Write(data, 0, data.Length);
            }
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
            var document = JsonSerializer.Deserialize(json, QuizPackageJsonContext.Default.QuizPackageDocument)
                ?? throw new InvalidQuizException("Не удалось прочитать пакет тестов.");

            var referencedPaths = CollectReferencedImagePaths(document);
            var images = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var totalBytes = 0L;
            foreach (var path in referencedPaths)
            {
                var archiveEntry = archive.GetEntry(path)
                    ?? throw new InvalidQuizException($"В пакете нет изображения «{path}».");

                if (archiveEntry.Length > QuizLimits.MaxImageBytes)
                {
                    throw new InvalidQuizException("Изображение больше 2 МБ.");
                }

                using var stream = archiveEntry.Open();
                var data = ReadCapped(stream, QuizLimits.MaxImageBytes);
                totalBytes += data.Length;
                if (totalBytes > QuizLimits.MaxPackageImageBytes)
                {
                    throw new InvalidQuizException("Слишком много изображений в пакете.");
                }

                images[path] = data;
            }

            return document with { Images = images };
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

    private static HashSet<string> CollectReferencedImagePaths(QuizPackageDocument document)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var imagePath in (document.Quizzes ?? [])
                     .SelectMany(quiz => quiz.Questions ?? [])
                     .Select(question => question.Image))
        {
            if (string.IsNullOrWhiteSpace(imagePath))
            {
                continue;
            }

            if (!imagePath.StartsWith(ImagesFolderPrefix, StringComparison.Ordinal)
                || imagePath.Length <= ImagesFolderPrefix.Length
                || imagePath.Contains("..", StringComparison.Ordinal)
                || imagePath.Contains('\\', StringComparison.Ordinal))
            {
                throw new InvalidQuizException($"В пакете нет изображения «{imagePath}».");
            }

            paths.Add(imagePath);
        }

        return paths;
    }

    private static byte[] ReadCapped(Stream stream, int maxBytes)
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
                throw new InvalidQuizException("Изображение больше 2 МБ.");
            }

            memory.Write(buffer, 0, read);
        }

        return memory.ToArray();
    }

    private static void ValidateDocument(QuizPackageDocument document)
    {
        if (!string.Equals(document.Format, FormatId, StringComparison.Ordinal))
        {
            throw new InvalidQuizException("Неизвестный формат пакета тестов.");
        }

        if (document.Version < MinSupportedFormatVersion || document.Version > FormatVersion)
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
