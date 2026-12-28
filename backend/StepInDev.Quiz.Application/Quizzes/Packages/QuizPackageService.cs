using StepInDev.Quiz.Application.Abstractions;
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
        var folderNameSet = CollectNormalizedFolderNames(folderNames);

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

            var questions = await ExportQuestions(quiz, packageImages, cancellationToken);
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

        return QuizPackageArchive.ZipDocument(document);
    }

    public QuizPackageDocument Read(Stream packageStream)
    {
        ArgumentNullException.ThrowIfNull(packageStream);

        var document = QuizPackageArchive.ReadDocument(packageStream);
        ValidateDocument(document);
        return document;
    }

    public Task<PackageImportAnalysis> AnalyzeImport(
        QuizPackageDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ValidateDocument(document);
        return QuizPackageContentComparer.AnalyzeAsync(document, _repository, cancellationToken);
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
        var choices = PackageImportCopyNamer.ResolveChoices(
            quizzes.Count,
            selection.QuizIndexes,
            selection.ItemChoices,
            "теста",
            static message => new InvalidQuizException(message));

        if (choices.Count == 0 && selection.FolderNames.Count == 0)
        {
            throw new InvalidQuizException("Нечего импортировать.");
        }

        var folderIdsByName = await EnsureImportFolders(quizzes, choices, selection.FolderNames, cancellationToken);
        var titlesByFolder = await LoadTitlesForCopies(choices, cancellationToken);
        var needsNewQuizDefaults = choices.Any(choice => choice.Action != PackageImportAction.Overwrite);
        var defaults = needsNewQuizDefaults
            ? (await _newQuizDefaults.Load(cancellationToken)).Normalized()
            : null;
        var markScaleId = needsNewQuizDefaults
            ? await _markScales.GetDefaultId(cancellationToken)
            : null;

        var importedQuizIds = new List<Guid>(choices.Count);
        var overwrittenCount = 0;

        foreach (var choice in choices)
        {
            var entry = quizzes[choice.Index];
            if (choice.Action == PackageImportAction.Overwrite)
            {
                var targetId = choice.OverwriteTargetId!.Value;
                var existing = await _repository.GetById(targetId, cancellationToken)
                    ?? throw new QuizNotFoundException(targetId);
                var questions = await ToQuestions(entry.Questions, document.Images, cancellationToken);
                existing.ReplaceContent(entry.Title ?? string.Empty, questions, _timeProvider.GetUtcNow());
                await _repository.SaveChanges(cancellationToken);
                overwrittenCount++;
                importedQuizIds.Add(existing.Id);
                continue;
            }

            var folderId = ResolveFolderId(entry.FolderName, folderIdsByName);
            var title = choice.Action == PackageImportAction.AddCopy
                ? BuildCopyTitle(entry.Title, folderId, titlesByFolder)
                : entry.Title ?? string.Empty;

            var quiz = await CreateImportedQuiz(
                entry,
                title,
                folderId,
                document.Images,
                defaults!,
                markScaleId,
                cancellationToken);
            await _repository.Add(quiz, cancellationToken);
            importedQuizIds.Add(quiz.Id);
        }

        var allFolderNames = folderIdsByName.Keys
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new QuizPackageImportResult(importedQuizIds, allFolderNames, overwrittenCount);
    }

    private async Task<List<QuizPackageQuestion>> ExportQuestions(
        Domain.Quizzes.Quiz quiz,
        Dictionary<string, byte[]> packageImages,
        CancellationToken cancellationToken)
    {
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

        return questions;
    }

    private async Task<Dictionary<string, Guid>> EnsureImportFolders(
        IReadOnlyList<QuizPackageEntry> quizzes,
        IReadOnlyList<PackageImportItemChoice> choices,
        IReadOnlyList<string> explicitFolderNames,
        CancellationToken cancellationToken)
    {
        var folderNamesToEnsure = CollectNormalizedFolderNames(explicitFolderNames);
        foreach (var choice in choices.Where(item => item.Action != PackageImportAction.Overwrite))
        {
            var folderName = PackageImportCopyNamer.NormalizeFolderName(quizzes[choice.Index].FolderName);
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

    private async Task<Domain.Quizzes.Quiz> CreateImportedQuiz(
        QuizPackageEntry entry,
        string title,
        Guid? folderId,
        IReadOnlyDictionary<string, byte[]> images,
        NewQuizDefaults defaults,
        Guid? markScaleId,
        CancellationToken cancellationToken)
    {
        var questions = await ToQuestions(entry.Questions, images, cancellationToken);
        var code = await NextUniqueCode(cancellationToken);
        var quiz = Domain.Quizzes.Quiz.Create(
            _timeProvider,
            folderId,
            defaults.Mode,
            defaults.TimeLimitMinutes,
            markScaleId,
            defaults.QuestionShuffle,
            code);
        quiz.ReplaceContent(title, questions, _timeProvider.GetUtcNow());
        return quiz;
    }

    private Task<string> NextUniqueCode(CancellationToken cancellationToken) =>
        _joinCodes is not null
            ? _joinCodes.GenerateUnique(cancellationToken)
            : JoinCodeService.GenerateUniqueAsync(
                _repository.IsCodeTaken,
                "Не удалось подобрать уникальный код теста.",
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

        var folder = QuizFolder.Create(name, _timeProvider);
        await _repository.AddFolder(folder, cancellationToken);
        return folder.Id;
    }

    private static QuizPackageQuestion ToPackageQuestion(Question question, string? imagePath) =>
        new(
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

    private static string PackageImagePath(QuizImage image) =>
        $"{ImagesFolderPrefix}{image.Id}.{QuizImage.FileExtension(image.ContentType)}";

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
}
