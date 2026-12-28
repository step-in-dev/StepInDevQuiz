using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Quizzes;

internal static class QuizPackageContentComparer
{
    public static async Task<PackageImportAnalysis> AnalyzeAsync(
        QuizPackageDocument document,
        IQuizRepository repository,
        CancellationToken cancellationToken)
    {
        var folders = await repository.ListFolders(cancellationToken);
        var library = await repository.ListLibrary(cancellationToken);

        var existingFolderNames = new HashSet<string>(
            folders.Select(folder => folder.Name),
            StringComparer.Ordinal);
        var folderIdsByName = folders.ToDictionary(folder => folder.Name, folder => folder.Id, StringComparer.Ordinal);
        var context = new CompareContext(
            document.Images,
            folderIdsByName,
            GroupLibraryEntries(library),
            repository);

        var quizzes = document.Quizzes ?? [];
        var results = new List<PackageImportEntryAnalysis>(quizzes.Count);

        for (var index = 0; index < quizzes.Count; index++)
        {
            var analysis = await AnalyzeEntryAsync(index, quizzes[index], context, cancellationToken);
            results.Add(analysis);
        }

        return new PackageImportAnalysis(results, existingFolderNames);
    }

    private sealed class CompareContext(
        IReadOnlyDictionary<string, byte[]> images,
        Dictionary<string, Guid> folderIdsByName,
        Dictionary<Guid, Dictionary<string, List<QuizLibraryEntry>>> byFolderAndTitle,
        IQuizRepository repository)
    {
        public IReadOnlyDictionary<string, byte[]> Images { get; } = images;
        public Dictionary<string, Guid> FolderIdsByName { get; } = folderIdsByName;
        public Dictionary<Guid, Dictionary<string, List<QuizLibraryEntry>>> ByFolderAndTitle { get; } = byFolderAndTitle;
        public IQuizRepository Repository { get; } = repository;
        public Dictionary<Guid, QuizAggregate> LoadedById { get; } = [];
    }

    private static async Task<PackageImportEntryAnalysis> AnalyzeEntryAsync(
        int index,
        QuizPackageEntry entry,
        CompareContext context,
        CancellationToken cancellationToken)
    {
        var folderName = PackageImportCopyNamer.NormalizeFolderName(entry.FolderName);
        var folderKey = Guid.Empty;
        if (folderName is not null && !context.FolderIdsByName.TryGetValue(folderName, out folderKey))
        {
            return new PackageImportEntryAnalysis(index, PackageImportMatchStatus.New);
        }

        var titleKey = PackageImportCopyNamer.NormalizeTitle(entry.Title);
        if (!context.ByFolderAndTitle.TryGetValue(folderKey, out var byTitle)
            || !byTitle.TryGetValue(titleKey, out var candidates)
            || candidates.Count == 0)
        {
            return new PackageImportEntryAnalysis(index, PackageImportMatchStatus.New);
        }

        foreach (var candidateId in candidates.Select(candidate => candidate.Id))
        {
            if (!context.LoadedById.TryGetValue(candidateId, out var existingQuiz))
            {
                var loaded = await context.Repository.GetById(candidateId, cancellationToken);
                if (loaded is null)
                {
                    continue;
                }

                existingQuiz = loaded;
                context.LoadedById[candidateId] = existingQuiz;
            }

            if (ContentEquals(existingQuiz, entry, context.Images))
            {
                return new PackageImportEntryAnalysis(index, PackageImportMatchStatus.Identical);
            }
        }

        if (candidates.Count == 1)
        {
            var single = candidates[0];
            return new PackageImportEntryAnalysis(
                index,
                PackageImportMatchStatus.Changed,
                OverwriteTargetId: single.Id,
                TargetHasAttempts: single.LastAttemptAt is not null);
        }

        // Multiple existing quizzes in the same folder share this title and none matches content.
        // Overwrite is disabled so the teacher cannot accidentally clobber the wrong quiz.
        return new PackageImportEntryAnalysis(index, PackageImportMatchStatus.Changed);
    }

    private static Dictionary<Guid, Dictionary<string, List<QuizLibraryEntry>>> GroupLibraryEntries(
        IReadOnlyList<QuizLibraryEntry> library)
    {
        var grouped = new Dictionary<Guid, Dictionary<string, List<QuizLibraryEntry>>>();
        foreach (var entry in library)
        {
            var folderKey = entry.FolderId ?? Guid.Empty;
            if (!grouped.TryGetValue(folderKey, out var byTitle))
            {
                byTitle = new Dictionary<string, List<QuizLibraryEntry>>(StringComparer.CurrentCultureIgnoreCase);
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

    private static bool ContentEquals(
        QuizAggregate existingQuiz,
        QuizPackageEntry incoming,
        IReadOnlyDictionary<string, byte[]> images)
    {
        var existingTitle = PackageImportCopyNamer.NormalizeTitle(existingQuiz.Title);
        var incomingTitle = PackageImportCopyNamer.NormalizeTitle(incoming.Title);
        if (!string.Equals(existingTitle, incomingTitle, StringComparison.Ordinal))
        {
            return false;
        }

        var existingQuestions = existingQuiz.Questions.OrderBy(question => question.Order).ToList();
        var incomingQuestions = incoming.Questions ?? [];
        if (existingQuestions.Count != incomingQuestions.Count)
        {
            return false;
        }

        for (var i = 0; i < existingQuestions.Count; i++)
        {
            if (!QuestionEquals(existingQuestions[i], incomingQuestions[i], images))
            {
                return false;
            }
        }

        return true;
    }

    private static bool QuestionEquals(
        Question existing,
        QuizPackageQuestion incoming,
        IReadOnlyDictionary<string, byte[]> images)
    {
        if (existing.Type != incoming.Type
            || existing.Points != QuizLimits.NormalizeQuestionPoints(incoming.Points)
            || !string.Equals(existing.Prompt ?? string.Empty, incoming.Prompt ?? string.Empty, StringComparison.Ordinal)
            || !string.Equals(existing.AcceptedAnswer ?? string.Empty, incoming.AcceptedAnswer ?? string.Empty, StringComparison.Ordinal))
        {
            return false;
        }

        if (!ImageEquals(existing.ImageId, incoming.Image, images))
        {
            return false;
        }

        if (!OpenTextRule.ValuesEqual(
                existing.OpenTextRule?.NormalizeForStorage(),
                incoming.OpenTextRule?.NormalizeForStorage()))
        {
            return false;
        }

        return ChoicesEqual(existing.Choices, incoming.Choices);
    }

    private static bool ImageEquals(
        string? existingImageId,
        string? incomingImagePath,
        IReadOnlyDictionary<string, byte[]> images)
    {
        if (string.IsNullOrWhiteSpace(incomingImagePath))
        {
            return string.IsNullOrWhiteSpace(existingImageId);
        }

        if (!images.TryGetValue(incomingImagePath, out var bytes))
        {
            return false;
        }

        var incomingImageId = QuizImage.ComputeId(bytes);
        return string.Equals(existingImageId, incomingImageId, StringComparison.Ordinal);
    }

    private static bool ChoicesEqual(
        IReadOnlyList<Choice> existingChoices,
        IReadOnlyList<QuizPackageChoice>? incomingChoices)
    {
        var orderedExisting = existingChoices.OrderBy(choice => choice.Order).ToList();
        var incoming = incomingChoices ?? [];
        if (orderedExisting.Count != incoming.Count)
        {
            return false;
        }

        for (var i = 0; i < orderedExisting.Count; i++)
        {
            var left = orderedExisting[i];
            var right = incoming[i];
            if (left.IsCorrect != right.IsCorrect
                || !string.Equals(left.Text ?? string.Empty, right.Text ?? string.Empty, StringComparison.Ordinal)
                || !string.Equals(left.Match ?? string.Empty, right.Match ?? string.Empty, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
