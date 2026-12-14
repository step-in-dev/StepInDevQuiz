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
            request.MaterialsFolderPath,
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
                LlmGenerationStatuses.WritingCrosswordWords),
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
            request.MaterialsFolderPath,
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
                LlmGenerationStatuses.WritingCrosswordClues),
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
                $"Слово «{answer}» может содержать только буквы, цифры и дефис.");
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

        var index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            var beforeOk = index == 0 || !CrosswordText.IsAllowedAnswerChar(haystack[index - 1]);
            var after = index + needle.Length;
            var afterOk = after == haystack.Length || !CrosswordText.IsAllowedAnswerChar(haystack[after]);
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
        string? teacherInstructions)
    {
        var searchRules = MaterialPromptGuidance.SearchEfficiencyRules("stop calling tools and write the crossword from the topic directly");
        var intro = hasMaterials
            ? $"""
            You generate school crossword word lists from a teacher-supplied materials folder.

            {MaterialPromptGuidance.ToolCatalogBlock}

            {searchRules}
            When that text has enough standalone single-word terms for the requested number of words, reply with the crossword json only. Do not wrap it in markdown.
            Names, terms, and spelling come from the materials. Do not replace them with a synonym from another book. Skip a materials term written in another alphabet rather than using it as a crossword word.
            """
            : """
            You generate school crossword word lists. Reply with a json object only.
            """;

        var languageRule = hasMaterials
            ? """
            - Write title, words, and clues in the language of the materials. If the teacher's topic text under "Topic and focus" explicitly asks for another language, use that language instead.
            """
            : """
            - Write title, words, and clues in the same language as the teacher's topic text under "Topic and focus". If that topic explicitly asks for another language, use that language instead.
            """;
        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(teacherInstructions);
        return $$"""
            {{intro}}

            JSON shape:
            {
              "title": "Crossword title",
              "entries": [
                { "word": "PROCESSOR", "clue": "the main chip of a computer" },
                { "word": "MONITOR", "clue": "a screen that shows the image" }
              ]
            }

            Rules:
            - title and every word and clue must be non-empty.
            - Return exactly the requested number of entries.
            - Output compact minified JSON on a single line without indentation or extra whitespace outside string values.
            - Each word is one token: letters, digits, and hyphen only. No spaces.
            - Pick only standalone single-word terms. If a concept is a multi-word phrase whose modifier carries the meaning, skip it. Do not drop an adjective or qualifier, and do not glue the words together.
            - Prefer the canonical base form: a singular nominative noun, or an established single-token term or abbreviation written in the crossword's alphabet. Do not use a plural or a standalone adjective unless the term itself is only used that way.
            - Word length is {{CrosswordLimits.MinWordLength}} to {{CrosswordLimits.MaxWordLength}} characters after trimming.
            - Clue length is at most {{CrosswordLimits.MaxClueLength}} characters.
            - Each clue is a single line: no CR or LF characters.
            - Words are unique after uppercasing and replacing Ё with Е.
            - Prefer words that share letters so they can intersect in a crossword grid.
            - A clue does not contain its own answer, neither as a whole word nor as the same letters with different case.
            - Each clue uniquely identifies that exact single word: not a narrower multi-word subtype, and not a definition that fits many other terms.
              Bad: { "word": "EDITOR", "clue": "a program for creating web pages without knowing markup" } — that describes a visual editor, not any editor.
              Good: skip the multi-word phrase and pick another standalone term from the topic (TAG, BROWSER) whose clue uniquely identifies that word.
            - Clues are short classroom definitions, not riddles and not jokes.
            {{languageRule}}
            - Every word must be in that language and use a single alphabet/script (for example, all Cyrillic or all Latin). Never mix scripts across words or inside one word (such as HTML-ТЕГ), because words in different alphabets cannot intersect on a crossword grid.
            - If a term or abbreviation from the topic or materials is normally written in another alphabet (for example, HTML, CSS, URL, or HTTP in a Cyrillic crossword), skip it as a crossword word and pick another standalone term written in the crossword's alphabet instead. Do not transliterate it into a non-standard spelling (such as ХТМЛ). Foreign-script terms may still appear in clues when needed.
            - Do not wrap the JSON reply in a markdown fence.
            {{teacherBlock}}
            """;
    }

    internal static string BuildWordsUserPrompt(string prompt, int wordCount, bool hasMaterials, string? materialFilesSummary = null)
    {
        var materials = hasMaterials
            ? MaterialPromptGuidance.FormatUserMaterialsBlock(
                "Read the matching lines once, then write the words. Names and terms come from those lines.",
                materialFilesSummary)
            : string.Empty;

        return $"""
            Number of words: {wordCount}
            Return exactly {wordCount} entries.
            {materials}
            Topic and focus:
            {prompt}
            """;
    }

    internal static string BuildCluesSystemPrompt(bool hasMaterials, string? teacherInstructions)
    {
        var searchRules = MaterialPromptGuidance.SearchEfficiencyRules("stop calling tools and write the clues from the given words and topic directly");
        var intro = hasMaterials
            ? $"""
            You write crossword clues for a teacher-supplied list of words, using an optional materials folder.

            {MaterialPromptGuidance.ToolCatalogBlock}

            {searchRules}
            When that text is enough for the clues, reply with the crossword json only. Do not wrap it in markdown.
            Names, terms, and spelling come from the materials when they cover a word.
            """
            : """
            You write crossword clues for a teacher-supplied list of words. Reply with a json object only.
            """;

        var languageRule = hasMaterials
            ? """
            - Write clues in the language of the materials. If the teacher's topic text under "Topic and focus" explicitly asks for another language, use that language instead.
            """
            : """
            - Write clues in the same language as the words, existing clues, and any teacher topic text. If the topic explicitly asks for another language, use that language instead.
            """;
        var teacherBlock = GeneratedQuizWritingRules.TeacherInstructionsBlock(teacherInstructions);
        return $$"""
            {{intro}}

            JSON shape:
            {
              "entries": [
                { "word": "PROCESSOR", "clue": "the main chip of a computer" },
                { "word": "MONITOR", "clue": "a screen that shows the image" }
              ]
            }

            Rules:
            - Return one entry for each requested word. Do not add, drop, or rename words.
            - Output compact minified JSON on a single line without indentation or extra whitespace outside string values.
            - Copy each word exactly as given (you may uppercase it).
            - Clue length is at most {{CrosswordLimits.MaxClueLength}} characters.
            - Each clue is a single line: no CR or LF characters.
            - A clue does not contain its own answer, neither as a whole word nor as the same letters with different case.
            - Each clue defines that exact given word: not a narrower multi-word subtype that contains it, and not a definition so vague it fits many other terms.
            - Clues are short classroom definitions, not riddles and not jokes.
            - Match the style of any existing clues in the user message.
            {{languageRule}}
            - Do not wrap the JSON reply in a markdown fence.
            {{teacherBlock}}
            """;
    }

    internal static string BuildCluesUserPrompt(
        IReadOnlyList<string> words,
        IReadOnlyList<CrosswordEntry> existingEntries,
        string prompt,
        bool hasMaterials,
        string? materialFilesSummary = null)
    {
        var materials = hasMaterials
            ? MaterialPromptGuidance.FormatUserMaterialsBlock(
                "Read the matching lines once, then write the clues.",
                materialFilesSummary)
            : string.Empty;

        var topic = prompt.Length == 0
            ? string.Empty
            : $"""

              Topic and focus:
              {prompt}
              """;

        var existing = existingEntries.Count == 0
            ? string.Empty
            : $"""

              Existing clues (style only; do not change these words):
              {string.Join('\n', existingEntries.Select(entry => $"{entry.Answer} — {entry.Clue}"))}
              """;

        return $"""
            Write a clue for each of these words:
            {string.Join('\n', words)}
            {existing}{topic}{materials}
            """;
    }

}
