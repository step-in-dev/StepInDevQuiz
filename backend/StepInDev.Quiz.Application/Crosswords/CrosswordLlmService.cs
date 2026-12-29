using System.Text.Json;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed class CrosswordLlmService : ICrosswordLlmService
{
    public const int DefaultWordCount = 10;
    public const int MinWordCount = 1;
    public static int MaxWordCount => CrosswordLimits.MaxWords;

    private readonly ILlmChatClient _chatClient;

    public CrosswordLlmService(ILlmChatClient chatClient)
    {
        _chatClient = chatClient;
    }

    public async Task<GeneratedCrosswordWords> GenerateWords(
        CrosswordWordsGenerationRequest request,
        LlmSettings settings,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(settings);

        var prompt = request.Prompt?.Trim() ?? string.Empty;
        if (prompt.Length == 0)
        {
            throw new QuizGenerationException("Опишите тему кроссворда.");
        }

        var configured = LlmGenerationHelper.RequireConfigured(settings);
        var wordCount = ClampWordCount(request.WordCount);
        var materialSession = LlmGenerationHelper.CreateMaterialSession(
            request.Materials,
            toolProgress);
        var systemPrompt = BuildWordsSystemPrompt(
            materialSession.HasMaterials,
            materialSession.TeacherInstructions);
        var userPrompt = BuildWordsUserPrompt(
            prompt,
            wordCount,
            materialSession.HasMaterials,
            materialSession.InlineFileList);
        return await CompleteAsync(
            new LlmCompletionRequest(
                systemPrompt,
                userPrompt,
                configured,
                materialSession.Tools,
                toolProgress,
                LlmGenerationStatuses.WritingCrosswordWords,
                LlmReasoningEffort.Medium),
            document => ToGeneratedWords(document, wordCount, requireTitle: true),
            cancellationToken);
    }

    public async Task<IReadOnlyList<CrosswordEntry>> GenerateClues(
        CrosswordCluesGenerationRequest request,
        LlmSettings settings,
        IProgress<LlmToolActivity>? toolProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(request.Words);
        ArgumentNullException.ThrowIfNull(request.ExistingEntries);

        if (request.Words.Count == 0)
        {
            throw new QuizGenerationException("Нет слов без описания.");
        }

        var configured = LlmGenerationHelper.RequireConfigured(settings);
        var prompt = request.Prompt?.Trim() ?? string.Empty;
        var materialSession = LlmGenerationHelper.CreateMaterialSession(
            request.Materials,
            toolProgress);
        var systemPrompt = BuildCluesSystemPrompt(
            materialSession.HasMaterials,
            materialSession.TeacherInstructions);
        var userPrompt = BuildCluesUserPrompt(
            request.Words,
            request.ExistingEntries,
            prompt,
            materialSession.HasMaterials,
            materialSession.InlineFileList);
        return await CompleteAsync(
            new LlmCompletionRequest(
                systemPrompt,
                userPrompt,
                configured,
                materialSession.Tools,
                toolProgress,
                LlmGenerationStatuses.WritingCrosswordClues,
                LlmReasoningEffort.Medium),
            document => ToGeneratedClues(document, request.Words),
            cancellationToken);
    }

    public static int ClampWordCount(int wordCount)
    {
        if (wordCount <= 0)
        {
            return DefaultWordCount;
        }

        return Math.Clamp(wordCount, MinWordCount, MaxWordCount);
    }

    private Task<T> CompleteAsync<T>(
        LlmCompletionRequest request,
        Func<GeneratedCrosswordDocument, T> convert,
        CancellationToken cancellationToken) =>
        LlmGenerationHelper.CompleteWithRepairAsync(
            _chatClient,
            request,
            content => convert(ParseDocument(content)),
            LlmRepairKind.Crossword,
            cancellationToken);

    internal static GeneratedCrosswordDocument ParseDocument(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new QuizGenerationException("Модель вернула пустой ответ.");
        }

        var json = LlmGenerationHelper.StripMarkdownFence(content);
        try
        {
            return JsonSerializer.Deserialize(json, GeneratedCrosswordJsonContext.Default.GeneratedCrosswordDocument)
                ?? throw new QuizGenerationException("Модель не вернула объект кроссворда.");
        }
        catch (JsonException ex)
        {
            throw new QuizGenerationException("Модель вернула некорректный JSON.", ex);
        }
    }

    internal static GeneratedCrosswordWords ToGeneratedWords(
        GeneratedCrosswordDocument document,
        int wordCount,
        bool requireTitle)
    {
        var title = document.Title?.Trim() ?? string.Empty;
        if (requireTitle && title.Length == 0)
        {
            throw new QuizGenerationException("У сгенерированного кроссворда нет названия.");
        }

        var entries = ParseEntries(document, wordCount);
        if (entries.Count != wordCount)
        {
            throw new QuizGenerationException(
                entries.Count == 0
                    ? "Модель не вернула ни одного слова."
                    : $"Модель вернула {entries.Count} из {wordCount} слов.");
        }

        return new GeneratedCrosswordWords(title, entries);
    }

    internal static IReadOnlyList<CrosswordEntry> ToGeneratedClues(
        GeneratedCrosswordDocument document,
        IReadOnlyList<string> requestedWords)
    {
        var requested = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rawWord in requestedWords)
        {
            requested.Add(CrosswordText.NormalizeAnswer(rawWord));
        }

        var byAnswer = new Dictionary<string, CrosswordEntry>(StringComparer.Ordinal);
        foreach (var item in EnumerateEntries(document))
        {
            var answer = CrosswordText.NormalizeAnswer(item.Word ?? string.Empty);
            if (!requested.Contains(answer) || byAnswer.ContainsKey(answer))
            {
                continue;
            }

            var clue = CrosswordText.NormalizeClue(item.Clue ?? string.Empty);
            ValidateGeneratedEntry(answer, clue, new HashSet<string>(StringComparer.Ordinal));
            byAnswer.Add(answer, new CrosswordEntry(answer, clue));
        }

        var filled = new List<CrosswordEntry>(requestedWords.Count);
        foreach (var rawWord in requestedWords)
        {
            var answer = CrosswordText.NormalizeAnswer(rawWord);
            if (!byAnswer.TryGetValue(answer, out var entry))
            {
                throw new QuizGenerationException($"Модель не вернула описание для слова «{answer}».");
            }

            filled.Add(entry);
        }

        return filled;
    }

    private static List<CrosswordEntry> ParseEntries(GeneratedCrosswordDocument document, int take)
    {
        var entries = new List<CrosswordEntry>(take);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in EnumerateEntries(document))
        {
            if (entries.Count == take)
            {
                break;
            }

            var answer = CrosswordText.NormalizeAnswer(item.Word ?? string.Empty);
            var clue = CrosswordText.NormalizeClue(item.Clue ?? string.Empty);
            ValidateGeneratedEntry(answer, clue, seen);
            entries.Add(new CrosswordEntry(answer, clue));
        }

        return entries;
    }

    private static IEnumerable<GeneratedCrosswordEntryDocument> EnumerateEntries(
        GeneratedCrosswordDocument document) =>
        document.Entries?.OfType<GeneratedCrosswordEntryDocument>() ?? [];

    internal static void ValidateGeneratedEntry(string answer, string clue, HashSet<string> seen)
    {
        if (answer.Length == 0)
        {
            throw new QuizGenerationException("Модель вернула пустое слово.");
        }

        if (answer.Contains(' ', StringComparison.Ordinal))
        {
            throw new QuizGenerationException($"Слово «{answer}» должно быть одним словом без пробелов.");
        }

        if (!answer.All(CrosswordText.IsAllowedAnswerChar))
        {
            throw new QuizGenerationException(
                $"Слово «{answer}» может содержать только буквы, цифры, дефис и апостроф.");
        }

        if (!answer.Any(CrosswordText.IsEditableAnswerChar))
        {
            throw new QuizGenerationException(
                $"Слово «{answer}» должно содержать хотя бы одну букву или цифру.");
        }

        if (answer.Length < CrosswordLimits.MinWordLength)
        {
            throw new QuizGenerationException(
                $"Слово «{answer}» слишком короткое — минимум {CrosswordLimits.MinWordLength} буквы.");
        }

        if (answer.Length > CrosswordLimits.MaxWordLength)
        {
            throw new QuizGenerationException(
                $"Слово «{answer}» слишком длинное — максимум {CrosswordLimits.MaxWordLength} букв.");
        }

        if (clue.Length == 0)
        {
            throw new QuizGenerationException($"У слова «{answer}» нет описания.");
        }

        if (clue.Contains('\n', StringComparison.Ordinal) || clue.Contains('\r', StringComparison.Ordinal))
        {
            throw new QuizGenerationException($"Описание для «{answer}» должно быть в одну строку.");
        }

        if (clue.Length > CrosswordLimits.MaxClueLength)
        {
            throw new QuizGenerationException(
                $"Описание для «{answer}» слишком длинное — максимум {CrosswordLimits.MaxClueLength} символов.");
        }

        if (ClueContainsAnswer(answer, clue))
        {
            throw new QuizGenerationException($"Описание для «{answer}» не должно содержать это слово.");
        }

        if (!seen.Add(answer))
        {
            throw new QuizGenerationException($"Слово «{answer}» повторяется.");
        }
    }

    internal static bool ClueContainsAnswer(string answer, string clue)
    {
        var needle = CrosswordText.NormalizeAnswer(answer);
        var haystack = CrosswordText.NormalizeAnswer(clue);
        if (needle.Length == 0)
        {
            return false;
        }

        if (!needle.Contains('Ё', StringComparison.Ordinal))
        {
            haystack = haystack.Replace('Ё', 'Е');
        }

        var index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            var beforeOk = index == 0 || !CrosswordText.IsEditableAnswerChar(haystack[index - 1]);
            var after = index + needle.Length;
            var afterOk = after == haystack.Length || !CrosswordText.IsEditableAnswerChar(haystack[after]);
            if (beforeOk && afterOk)
            {
                return true;
            }

            index++;
        }

        return false;
    }

    internal static string BuildWordsSystemPrompt(
        bool hasMaterials,
        string? teacherInstructions) =>
        CrosswordLlmPrompts.BuildWordsSystemPrompt(hasMaterials, teacherInstructions);

    internal static string BuildWordsUserPrompt(
        string prompt,
        int wordCount,
        bool hasMaterials,
        string? materialFilesSummary = null) =>
        CrosswordLlmPrompts.BuildWordsUserPrompt(prompt, wordCount, hasMaterials, materialFilesSummary);

    internal static string BuildCluesSystemPrompt(bool hasMaterials, string? teacherInstructions) =>
        CrosswordLlmPrompts.BuildCluesSystemPrompt(hasMaterials, teacherInstructions);

    internal static string BuildCluesUserPrompt(
        IReadOnlyList<string> words,
        IReadOnlyList<CrosswordEntry> existingEntries,
        string prompt,
        bool hasMaterials,
        string? materialFilesSummary = null) =>
        CrosswordLlmPrompts.BuildCluesUserPrompt(words, existingEntries, prompt, hasMaterials, materialFilesSummary);
}
