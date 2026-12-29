using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Application.Tests.Support;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class CrosswordLlmServiceTests
{
    private static readonly LlmSettings Settings = new("https://api.deepseek.com", "test-key", "deepseek-flash");
    private static readonly string[] RepairStatusOnly = [LlmGenerationStatuses.Repairing];

    [Test]
    public async Task GenerateWords_MapsTitleAndEntries()
    {
        var service = new CrosswordLlmService(new FakeLlmChatClient(TwoWordsJson()));

        var generated = await service.GenerateWords(WordsRequest("Информатика", 2), Settings);

        Assert.That(generated.Title, Is.EqualTo("Компьютер"));
        Assert.That(generated.Entries, Has.Count.EqualTo(2));
        Assert.That(generated.Entries[0], Is.EqualTo(new CrosswordEntry("ПРОЦЕССОР", "главная микросхема компьютера")));
        Assert.That(generated.Entries[1], Is.EqualTo(new CrosswordEntry("МОНИТОР", "устройство вывода изображения")));
    }

    [Test]
    public async Task GenerateWords_SendsCountLanguageAndWritingStatus()
    {
        var client = new FakeLlmChatClient(TwoWordsJson());
        var service = new CrosswordLlmService(client);

        await service.GenerateWords(WordsRequest("Информатика, 5 класс", 2), Settings);

        Assert.That(client.LastUserPrompt, Does.Contain("Number of words: 2"));
        Assert.That(client.LastUserPrompt, Does.Contain("Информатика, 5 класс"));
        Assert.That(client.LastUserPrompt, Does.Contain("Return exactly 2 entries"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Return exactly the requested number of entries"));
        Assert.That(client.LastSystemPrompt, Does.Contain("same language as the teacher's topic text"));
        Assert.That(client.LastSystemPrompt, Does.Contain("single alphabet/script"));
        Assert.That(client.LastSystemPrompt, Does.Contain("standalone single-word terms"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not drop an adjective or qualifier"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Each clue uniquely identifies that exact single word"));
        Assert.That(client.LastSystemPrompt, Does.Contain("singular nominative noun"));
        Assert.That(client.LastWritingStatus, Is.EqualTo(LlmGenerationStatuses.WritingCrosswordWords));
        Assert.That(client.LastReasoningEffort, Is.EqualTo(LlmReasoningEffort.Medium));
        Assert.That(client.LastSystemPrompt, Does.Contain("any other answer from the crossword"));
        Assert.That(client.LastSystemPrompt, Does.Contain("do not mirror wording or cross-reference another entry's clue"));
        Assert.That(client.LastSystemPrompt, Does.Contain("factually accurate and grounded"));
        Assert.That(client.LastTools, Is.Null);
    }

    [Test]
    public void BuildWordsSystemPrompt_WithoutMaterials_FollowsTopicLanguageAndSingleAlphabet()
    {
        var prompt = CrosswordLlmService.BuildWordsSystemPrompt(hasMaterials: false, teacherInstructions: null);

        Assert.That(prompt, Does.Contain("same language as the teacher's topic text under \"Topic and focus\""));
        Assert.That(prompt, Does.Contain("If that topic explicitly asks for another language"));
        Assert.That(prompt, Does.Contain("abbreviation written in the crossword's alphabet"));
        Assert.That(prompt, Does.Contain("single alphabet/script"));
        Assert.That(prompt, Does.Contain("HTML-ТЕГ"));
        Assert.That(prompt, Does.Contain("skip it as a crossword word"));
        Assert.That(prompt, Does.Contain("Do not transliterate it into a non-standard spelling (such as ХТМЛ)"));
        Assert.That(prompt, Does.Contain("Language orthography:"));
        Assert.That(prompt, Does.Contain("Belarusian keep Ё distinct"));
        Assert.That(prompt, Does.Contain("Spanish keep Ñ distinct"));
        Assert.That(prompt, Does.Contain("any other answer from the crossword"));
        Assert.That(prompt, Does.Contain("do not mirror wording or cross-reference another entry's clue"));
        Assert.That(prompt, Does.Not.Contain("language of the materials"));
    }

    [Test]
    public void BuildWordsSystemPrompt_WithMaterials_FollowsMaterialsLanguageAndSingleAlphabet()
    {
        var prompt = CrosswordLlmService.BuildWordsSystemPrompt(hasMaterials: true, teacherInstructions: null);

        Assert.That(prompt, Does.Contain("enough standalone single-word terms for the requested number of words"));
        Assert.That(prompt, Does.Contain("Do not drop an adjective or qualifier"));
        Assert.That(prompt, Does.Contain("Each clue uniquely identifies that exact single word"));
        Assert.That(prompt, Does.Contain("singular nominative noun"));
        Assert.That(prompt, Does.Contain("visual editor, not any editor"));
        Assert.That(prompt, Does.Contain("Skip a materials term written in another alphabet"));
        Assert.That(prompt, Does.Contain("Write title, words, and clues in the language of the materials"));
        Assert.That(
            prompt,
            Does.Contain("If the teacher's topic text under \"Topic and focus\" explicitly asks for another language"));
        Assert.That(prompt, Does.Contain("single alphabet/script"));
        Assert.That(prompt, Does.Contain("Do not transliterate it into a non-standard spelling (such as ХТМЛ)"));
        Assert.That(prompt, Does.Contain("Language orthography:"));
        Assert.That(prompt, Does.Contain("Belarusian keep Ё distinct"));
        Assert.That(prompt, Does.Contain("Spanish keep Ñ distinct"));
        Assert.That(prompt, Does.Contain("any other answer from the crossword"));
        Assert.That(prompt, Does.Contain("do not mirror wording or cross-reference another entry's clue"));
        Assert.That(prompt, Does.Not.Contain("same language as the teacher's topic text under \"Topic and focus\""));
    }

    [Test]
    public void BuildCluesSystemPrompt_WithoutMaterials_FollowsWordsAndTopicLanguage()
    {
        var prompt = CrosswordLlmService.BuildCluesSystemPrompt(hasMaterials: false, teacherInstructions: null);

        Assert.That(prompt, Does.Contain("Each clue defines that exact given word"));
        Assert.That(prompt, Does.Contain("not a narrower multi-word subtype"));
        Assert.That(
            prompt,
            Does.Contain("same language as the words, existing clues, and any teacher topic text"));
        Assert.That(prompt, Does.Contain("If the topic explicitly asks for another language"));
        Assert.That(prompt, Does.Contain("any other answer in the crossword"));
        Assert.That(prompt, Does.Contain("do not mirror wording or cross-reference another entry's clue"));
        Assert.That(prompt, Does.Not.Contain("language of the materials"));
    }

    [Test]
    public void BuildCluesSystemPrompt_WithMaterials_FollowsMaterialsLanguage()
    {
        var prompt = CrosswordLlmService.BuildCluesSystemPrompt(hasMaterials: true, teacherInstructions: null);

        Assert.That(prompt, Does.Contain("Write clues in the language of the materials"));
        Assert.That(
            prompt,
            Does.Contain("If the teacher's topic text under \"Topic and focus\" explicitly asks for another language"));
        Assert.That(prompt, Does.Contain("any other answer in the crossword"));
        Assert.That(prompt, Does.Contain("do not mirror wording or cross-reference another entry's clue"));
        Assert.That(
            prompt,
            Does.Not.Contain("same language as the words, existing clues, and any teacher topic text"));
    }

    [Test]
    public void GenerateWords_EmptyPrompt_DoesNotCallLlm()
    {
        var client = new FakeLlmChatClient(TwoWordsJson());
        var service = new CrosswordLlmService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.GenerateWords(WordsRequest("  ", 2), Settings));
        Assert.That(ex!.Message, Does.Contain("тему кроссворда"));
        Assert.That(client.CallCount, Is.EqualTo(0));
    }

    [Test]
    public void GenerateWords_RejectsMissingSettings()
    {
        var service = new CrosswordLlmService(new FakeLlmChatClient(TwoWordsJson()));

        Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.GenerateWords(WordsRequest("Тема", 2), LlmSettings.Empty));
    }

    [Test]
    public async Task GenerateWords_RetriesOnceAfterInvalidJsonAndSucceeds()
    {
        const string badJson = "{ not json";
        var client = new FakeLlmChatClient(badJson, TwoWordsJson());
        var reported = new List<LlmToolActivity>();
        var service = new CrosswordLlmService(client);

        var generated = await service.GenerateWords(
            WordsRequest("Информатика", 2),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(generated.Entries, Has.Count.EqualTo(2));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("failed validation"));
        Assert.That(client.UserPrompts[1], Does.Contain("некорректный JSON"));
        Assert.That(client.ToolsPerCall[1], Is.Null);
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(RepairStatusOnly));
        Assert.That(
            client.ReasoningEffortsPerCall,
            Is.EqualTo(new[] { LlmReasoningEffort.Medium, LlmReasoningEffort.Medium }));
    }

    [Test]
    public async Task GenerateWords_RetriesWhenClueContainsAnswer()
    {
        const string revealing = """
            {
              "title": "Компьютер",
              "entries": [
                { "word": "ПРОЦЕССОР", "clue": "процессор компьютера" },
                { "word": "МОНИТОР", "clue": "устройство вывода изображения" }
              ]
            }
            """;
        var client = new FakeLlmChatClient(revealing, TwoWordsJson());
        var service = new CrosswordLlmService(client);

        var generated = await service.GenerateWords(WordsRequest("Информатика", 2), Settings);

        Assert.That(generated.Entries[0].Clue, Is.EqualTo("главная микросхема компьютера"));
        Assert.That(client.UserPrompts[1], Does.Contain("не должно содержать это слово"));
    }

    [Test]
    public async Task GenerateWords_WithMaterialsFolder_AttachesTools()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "notes.md"), "Процессор\n");
        await File.WriteAllTextAsync(Path.Combine(folder, "AGENTS.md"), "Use short clues.");
        var client = new FakeLlmChatClient(TwoWordsJson()) { ExecuteListFiles = true };
        try
        {
            var reported = new List<LlmToolActivity>();
            await new CrosswordLlmService(client).GenerateWords(
                WordsRequest("Информатика", 2, [MaterialSelection.Folder(folder)]),
                Settings,
                toolProgress: new CollectingProgress(reported));

            Assert.That(client.LastTools, Is.Not.Null);
            Assert.That(client.LastSystemPrompt, Does.Contain("list_files"));
            Assert.That(client.LastSystemPrompt, Does.Contain("----- AGENTS.md -----"));
            Assert.That(client.LastSystemPrompt, Does.Contain("Use short clues."));
            Assert.That(
                client.LastSystemPrompt,
                Does.Contain("enough standalone single-word terms for the requested number of words"));
            Assert.That(client.LastUserPrompt, Does.Contain("Materials folder"));
            Assert.That(reported.Select(activity => activity.Name), Does.Contain("list_files"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public void GenerateWords_MissingMaterialsFolder_DoesNotCallLlm()
    {
        var client = new FakeLlmChatClient(TwoWordsJson());
        var missing = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new CrosswordLlmService(client).GenerateWords(WordsRequest("Тема", 2, [MaterialSelection.Folder(missing)]), Settings));

        Assert.That(ex!.Message, Does.Contain("Папка с материалами"));
        Assert.That(client.CallCount, Is.EqualTo(0));
    }

    [Test]
    public void GenerateWords_FewerThanRequested_RetriesThenThrows()
    {
        var client = new FakeLlmChatClient(TwoWordsJson()) { RepeatLastResponse = true };
        var service = new CrosswordLlmService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.GenerateWords(WordsRequest("Информатика", 3), Settings));
        Assert.That(ex!.Message, Is.EqualTo("Модель вернула 2 из 3 слов."));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("2 из 3"));
    }

    [Test]
    public async Task GenerateWords_TakesRequestedCountAndIgnoresExtraEntries()
    {
        const string extra = """
            {
              "title": "Компьютер",
              "entries": [
                { "word": "процессор", "clue": "главная микросхема компьютера" },
                { "word": "монитор", "clue": "устройство вывода изображения" },
                { "word": "клавиатура", "clue": "устройство ввода" }
              ]
            }
            """;
        var generated = await new CrosswordLlmService(new FakeLlmChatClient(extra))
            .GenerateWords(WordsRequest("Информатика", 2), Settings);

        Assert.That(generated.Entries, Has.Count.EqualTo(2));
        Assert.That(generated.Entries[0].Answer, Is.EqualTo("ПРОЦЕССОР"));
        Assert.That(generated.Entries[1].Answer, Is.EqualTo("МОНИТОР"));
    }

    [Test]
    public async Task GenerateWords_SkipsNullEntries()
    {
        const string json = """
            {
              "title": "Компьютер",
              "entries": [
                null,
                { "word": "процессор", "clue": "главная микросхема компьютера" },
                { "word": "монитор", "clue": "устройство вывода изображения" }
              ]
            }
            """;
        var generated = await new CrosswordLlmService(new FakeLlmChatClient(json))
            .GenerateWords(WordsRequest("Информатика", 2), Settings);

        Assert.That(generated.Entries, Has.Count.EqualTo(2));
        Assert.That(generated.Entries[0].Answer, Is.EqualTo("ПРОЦЕССОР"));
    }

    [Test]
    public async Task GenerateWords_RetriesWhenClueContainsNewline()
    {
        const string broken = """
            {
              "title": "Компьютер",
              "entries": [
                { "word": "ПРОЦЕССОР", "clue": "короткое\nопределение" },
                { "word": "МОНИТОР", "clue": "устройство вывода изображения" }
              ]
            }
            """;
        var client = new FakeLlmChatClient(broken, TwoWordsJson());
        var service = new CrosswordLlmService(client);

        var generated = await service.GenerateWords(WordsRequest("Информатика", 2), Settings);

        Assert.That(generated.Entries[0].Clue, Is.EqualTo("главная микросхема компьютера"));
        Assert.That(client.UserPrompts[1], Does.Contain("одну строку"));
    }

    [Test]
    public async Task GenerateClues_FillsRequestedWordsAndIgnoresExtras()
    {
        var json = """
            {
              "entries": [
                { "word": "ПРОЦЕССОР", "clue": "главная микросхема компьютера" },
                { "word": "ЛИШНЕЕ", "clue": "не нужно" },
                { "word": "монитор", "clue": "устройство вывода изображения" }
              ]
            }
            """;
        var client = new FakeLlmChatClient(json);
        var service = new CrosswordLlmService(client);

        var clues = await service.GenerateClues(
            new CrosswordCluesGenerationRequest(
                ["процессор", "монитор"],
                [new CrosswordEntry("КОТ", "домашнее животное")],
                "5 класс"),
            Settings);

        Assert.That(clues, Has.Count.EqualTo(2));
        Assert.That(clues[0], Is.EqualTo(new CrosswordEntry("ПРОЦЕССОР", "главная микросхема компьютера")));
        Assert.That(clues[1], Is.EqualTo(new CrosswordEntry("МОНИТОР", "устройство вывода изображения")));
        Assert.That(client.LastUserPrompt, Does.Contain("процессор"));
        Assert.That(client.LastUserPrompt, Does.Contain("монитор"));
        Assert.That(client.LastUserPrompt, Does.Contain("КОТ — домашнее животное"));
        Assert.That(client.LastUserPrompt, Does.Contain("5 класс"));
        Assert.That(client.LastWritingStatus, Is.EqualTo(LlmGenerationStatuses.WritingCrosswordClues));
        Assert.That(client.LastReasoningEffort, Is.EqualTo(LlmReasoningEffort.Medium));
        Assert.That(client.LastUserPrompt, Does.Contain("style and forbidden answers"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not add, drop, or rename words"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Each clue defines that exact given word"));
        Assert.That(client.LastSystemPrompt, Does.Contain("any other answer in the crossword"));
    }

    [Test]
    public async Task GenerateClues_IgnoresInvalidExtraBeforeRequestedWord()
    {
        const string json = """
            {
              "entries": [
                { "word": "ЛИШНЕЕ", "clue": "лишнее это не нужно" },
                { "word": "КОТ", "clue": "домашнее животное" }
              ]
            }
            """;
        var clues = await new CrosswordLlmService(new FakeLlmChatClient(json)).GenerateClues(
            new CrosswordCluesGenerationRequest(["КОТ"], []),
            Settings);

        Assert.That(clues, Has.Count.EqualTo(1));
        Assert.That(clues[0], Is.EqualTo(new CrosswordEntry("КОТ", "домашнее животное")));
    }

    [Test]
    public async Task GenerateClues_FindsRequestedWordAfterMaxWordsExtras()
    {
        var extras = string.Join(
            ",\n",
            Enumerable.Range(1, CrosswordLimits.MaxWords)
                .Select(i => $$"""{ "word": "ЛИШ{{i}}", "clue": "лишнее {{i}}" }"""));
        var json = $$"""
            {
              "entries": [
                {{extras}},
                { "word": "КОТ", "clue": "домашнее животное" }
              ]
            }
            """;
        var clues = await new CrosswordLlmService(new FakeLlmChatClient(json)).GenerateClues(
            new CrosswordCluesGenerationRequest(["КОТ"], []),
            Settings);

        Assert.That(clues, Has.Count.EqualTo(1));
        Assert.That(clues[0], Is.EqualTo(new CrosswordEntry("КОТ", "домашнее животное")));
    }

    [Test]
    public async Task GenerateClues_SkipsNullEntries()
    {
        const string json = """
            {
              "entries": [
                null,
                { "word": "КОТ", "clue": "домашнее животное" }
              ]
            }
            """;
        var clues = await new CrosswordLlmService(new FakeLlmChatClient(json)).GenerateClues(
            new CrosswordCluesGenerationRequest(["КОТ"], []),
            Settings);

        Assert.That(clues, Has.Count.EqualTo(1));
        Assert.That(clues[0], Is.EqualTo(new CrosswordEntry("КОТ", "домашнее животное")));
    }

    [Test]
    public async Task GenerateClues_RetriesWhenClueContainsNewline()
    {
        const string broken = """
            {
              "entries": [
                { "word": "КОТ", "clue": "короткое\nживотное" }
              ]
            }
            """;
        const string fixedJson = """
            {
              "entries": [
                { "word": "КОТ", "clue": "домашнее животное" }
              ]
            }
            """;
        var client = new FakeLlmChatClient(broken, fixedJson);
        var clues = await new CrosswordLlmService(client).GenerateClues(
            new CrosswordCluesGenerationRequest(["КОТ"], []),
            Settings);

        Assert.That(clues[0].Clue, Is.EqualTo("домашнее животное"));
        Assert.That(client.UserPrompts[1], Does.Contain("одну строку"));
        Assert.That(
            client.ReasoningEffortsPerCall,
            Is.EqualTo(new[] { LlmReasoningEffort.Medium, LlmReasoningEffort.Medium }));
    }

    [Test]
    public void GenerateClues_MissingWord_RetriesThenThrows()
    {
        const string missing = """
            {
              "entries": [
                { "word": "ПРОЦЕССОР", "clue": "главная микросхема компьютера" }
              ]
            }
            """;
        var client = new FakeLlmChatClient(missing, missing);
        var service = new CrosswordLlmService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.GenerateClues(
                new CrosswordCluesGenerationRequest(["ПРОЦЕССОР", "МОНИТОР"], []),
                Settings));
        Assert.That(ex!.Message, Does.Contain("МОНИТОР"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public void GenerateClues_EmptyWords_DoesNotCallLlm()
    {
        var client = new FakeLlmChatClient(TwoWordsJson());
        var service = new CrosswordLlmService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.GenerateClues(new CrosswordCluesGenerationRequest([], []), Settings));
        Assert.That(ex!.Message, Does.Contain("Нет слов без описания"));
        Assert.That(client.CallCount, Is.EqualTo(0));
    }

    [Test]
    public void GenerateClues_AllowsEmptyPrompt()
    {
        var client = new FakeLlmChatClient("""
            {
              "entries": [
                { "word": "КОТ", "clue": "домашнее животное" }
              ]
            }
            """);
        var service = new CrosswordLlmService(client);

        Assert.DoesNotThrowAsync(() =>
            service.GenerateClues(new CrosswordCluesGenerationRequest(["КОТ"], []), Settings));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Topic and focus:"));
    }

    [Test]
    public void ClampWordCount_NonPositive_UsesDefault()
    {
        Assert.That(CrosswordLlmService.ClampWordCount(0), Is.EqualTo(CrosswordLlmService.DefaultWordCount));
        Assert.That(CrosswordLlmService.ClampWordCount(99), Is.EqualTo(CrosswordLimits.MaxWords));
        Assert.That(CrosswordLlmService.ClampWordCount(4), Is.EqualTo(4));
    }

    [Test]
    public void ClueContainsAnswer_WholeWordOnly()
    {
        Assert.That(CrosswordLlmService.ClueContainsAnswer("КОТ", "это кот дома"), Is.True);
        Assert.That(CrosswordLlmService.ClueContainsAnswer("КОТ", "который живёт дома"), Is.False);
        Assert.That(CrosswordLlmService.ClueContainsAnswer("LOOP", "The 'loop' statement"), Is.True);
        Assert.That(CrosswordLlmService.ClueContainsAnswer("CAN", "You can't skip it"), Is.False);
        Assert.That(CrosswordLlmService.ClueContainsAnswer("DON", "We don't allow it"), Is.False);
        Assert.That(CrosswordLlmService.ClueContainsAnswer("IT", "It's a protocol"), Is.False);
        Assert.That(CrosswordLlmService.ClueContainsAnswer("ПО", "по-разному работает"), Is.False);
        Assert.That(CrosswordLlmService.ClueContainsAnswer("ТО", "что-то важное"), Is.False);
        Assert.That(CrosswordLlmService.ClueContainsAnswer("ЕЖИК", "колючий ёжик"), Is.True);
        Assert.That(CrosswordLlmService.ClueContainsAnswer("АБ'ЁМ", "аб'ем вады"), Is.False);
    }

    [Test]
    public void ValidateGeneratedEntry_AcceptsMultilingualAnswers()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Assert.DoesNotThrow(() => CrosswordLlmService.ValidateGeneratedEntry("КАМП'ЮТАР", "прылада", seen));
        Assert.DoesNotThrow(() => CrosswordLlmService.ValidateGeneratedEntry("DISEÑO", "plan visual", seen));
    }

    private static CrosswordWordsGenerationRequest WordsRequest(
        string prompt,
        int wordCount,
        IReadOnlyList<MaterialSelection>? materials = null) =>
        new(prompt, wordCount, materials);

    [Test]
    public async Task GenerateWords_WithMaterialsFolder_InlinesFileListAndAddsSearchGuidance()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(folder.File("notes.md"), "Процессор\n");
        var client = new FakeLlmChatClient(TwoWordsJson());

        await new CrosswordLlmService(client).GenerateWords(
            WordsRequest("Информатика", 2, [MaterialSelection.Folder(folder.Path)]),
            Settings);

        var userPrompt = client.LastUserPrompt.ReplaceLineEndings("\n");
        Assert.That(userPrompt, Does.Contain("Files in materials folder"));
        Assert.That(userPrompt, Does.Contain("entries.\n\nMaterials folder:"));
        Assert.That(userPrompt, Does.Contain("notes.md (1 lines)\n\nTopic and focus:"));
        Assert.That(userPrompt, Does.Contain("notes.md"));
        Assert.That(client.LastSystemPrompt, Does.Contain("batch independent read_file calls in parallel"));
        Assert.That(client.LastSystemPrompt, Does.Contain("up to 400 lines"));
        Assert.That(
            client.LastSystemPrompt,
            Does.Contain("If two searches return no relevant matches for the topic, stop calling tools and write the crossword from the topic directly."));
    }

    [Test]
    public async Task GenerateClues_WithMaterialsFolder_InlinesFileListAndAddsSearchGuidance()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(folder.File("notes.md"), "Кот\n");
        const string json = """
            { "title": "Животные", "entries": [{ "word": "КОТ", "clue": "домашнее животное" }] }
            """;
        var client = new FakeLlmChatClient(json);

        var clues = await new CrosswordLlmService(client).GenerateClues(
            new CrosswordCluesGenerationRequest(["КОТ"], [], "Животные", [MaterialSelection.Folder(folder.Path)]),
            Settings);

        Assert.That(clues, Has.Count.EqualTo(1));
        Assert.That(client.LastUserPrompt, Does.Contain("Files in materials folder"));
        Assert.That(client.LastUserPrompt, Does.Contain("notes.md"));
        Assert.That(client.LastSystemPrompt, Does.Contain("batch independent read_file calls in parallel"));
        Assert.That(client.LastSystemPrompt, Does.Contain("up to 400 lines"));
        Assert.That(
            client.LastSystemPrompt,
            Does.Contain("If two searches return no relevant matches for the topic, stop calling tools and write the clues from the given words and topic directly."));
    }

    private static string TwoWordsJson() =>
        """
        {
          "title": "Компьютер",
          "entries": [
            { "word": "процессор", "clue": "главная микросхема компьютера" },
            { "word": "монитор", "clue": "устройство вывода изображения" }
          ]
        }
        """;


}
