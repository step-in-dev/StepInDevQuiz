using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizGenerationMaterialsTests
{
    [Test]
    public async Task Generate_WithoutMaterials_DoesNotAttachTools()
    {
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        var service = new QuizGenerationService(client);

        await service.Generate(Request("Year 7 fractions", 3), Settings);

        Assert.That(client.ToolsPerCall[0], Is.Null);
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("list_files"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Materials folder"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_WithMaterialsFolder_AttachesToolsAndMentionsThemInPrompts()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "syllabus.md"), "Equivalent fractions\n");
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3)) { ExecuteListFiles = true };
        try
        {
            var reported = new List<LlmToolActivity>();
            var generated = await new QuizGenerationService(client).Generate(
                Request("Year 7 fractions", 3, materials: [MaterialSelection.Folder(folder)]),
                Settings,
                toolProgress: new CollectingProgress(reported));

            Assert.That(generated.Title, Is.EqualTo("Fractions"));
            Assert.That(client.ToolsPerCall[0], Is.Not.Null);
            Assert.That(client.ToolsPerCall[0]!.Tools.Select(tool => tool.Name), Does.Contain("grep"));
            Assert.That(client.SystemPrompts[0], Does.Contain("list_files"));
            Assert.That(client.SystemPrompts[0], Does.Contain("grep"));
            Assert.That(client.SystemPrompts[0], Does.Contain("read_file"));
            Assert.That(client.SystemPrompts[0], Does.Contain("Names, terms, notation, commands, and wording come from the materials"));
            Assert.That(client.SystemPrompts[0], Does.Not.Contain("StepInDev"));
            Assert.That(client.SystemPrompts[0], Does.Not.Contain("is_free_left"));
            Assert.That(client.SystemPrompts[0], Does.Not.Contain("----- AGENTS.md -----"));
            Assert.That(client.UserPrompts[0], Does.Contain("Materials folder"));
            Assert.That(client.UserPrompts[0], Does.Contain("Names, terms, and notation in the questions come from those lines"));
            Assert.That(client.LastToolResult, Does.Contain("syllabus.md"));
            Assert.That(client.ProgressPerCall[0], Is.Not.Null);
            Assert.That(reported.Select(activity => activity.Name), Does.Contain("list_files"));
            Assert.That(reported[0].DisplayText, Is.EqualTo("Вызов list_files"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public void Generate_MissingMaterialsFolder_DoesNotCallLlm()
    {
        var client = new FakeLlmChatClient(MixedTypesJson());
        var missing = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizGenerationService(client).Generate(
                Request("Fractions", 1, materials: [MaterialSelection.Folder(missing)]),
                Settings));

        Assert.That(ex!.Message, Does.Contain("Папка с материалами"));
        Assert.That(client.CallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task Generate_WithRootAgentsFile_AddsTeacherInstructionsToSystemPrompt()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "syllabus.md"), "Equivalent fractions\n");
        await File.WriteAllTextAsync(
            Path.Combine(folder, "AGENTS.md"),
            "Avoid asking which colour fill(0, 80, 255) produces.\n");
        Directory.CreateDirectory(Path.Combine(folder, "unit1"));
        await File.WriteAllTextAsync(
            Path.Combine(folder, "unit1", "AGENTS.md"),
            "Nested agents must not reach the prompt.\n");
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        try
        {
            await new QuizGenerationService(client).Generate(
                Request("Year 7 fractions", 3, materials: [MaterialSelection.Folder(folder)]),
                Settings);

            var prompt = client.SystemPrompts[0];
            var rules = prompt.IndexOf("Return exactly", StringComparison.Ordinal);
            var start = prompt.IndexOf("----- AGENTS.md -----", StringComparison.Ordinal);
            var body = prompt.IndexOf("Avoid asking which colour fill(0, 80, 255) produces.", StringComparison.Ordinal);
            var end = prompt.IndexOf("----- end AGENTS.md -----", StringComparison.Ordinal);
            Assert.That(prompt, Does.Contain("Follow the teacher rules between the markers"));
            Assert.That(prompt, Does.Contain("They override a conflicting default above"));
            Assert.That(prompt, Does.Contain("They are not source material"));
            Assert.That(prompt, Does.Contain("Do not turn an example between the markers into a question"));
            Assert.That(rules, Is.GreaterThanOrEqualTo(0));
            Assert.That(start, Is.GreaterThan(rules));
            Assert.That(body, Is.GreaterThan(start));
            Assert.That(end, Is.GreaterThan(body));
            Assert.That(prompt, Does.Not.Contain("Nested agents must not reach the prompt."));
            Assert.That(client.UserPrompts[0], Does.Not.Contain("fill(0, 80, 255)"));
            Assert.That(client.CallCount, Is.EqualTo(2));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public async Task Generate_WithRootAgentsFile_ForwardsTeacherInstructionsToQuizAudit()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "syllabus.md"), "Program lines\n");
        await File.WriteAllTextAsync(
            Path.Combine(folder, "AGENTS.md"),
            "Avoid asking which colour fill(0, 80, 255) produces.\n");
        var client = new FakeLlmChatClient(OrderQuestionJson(), OkAuditJson(1));
        try
        {
            await new QuizGenerationService(client).Generate(
                Request("Layers", 1, QuizGenerationQuestionTypes.Order, materials: [MaterialSelection.Folder(folder)]),
                Settings);

            Assert.That(client.CallCount, Is.EqualTo(2));
            Assert.That(client.LastSystemPrompt, Does.Contain("----- AGENTS.md -----"));
            Assert.That(client.LastSystemPrompt, Does.Contain("Avoid asking which colour fill(0, 80, 255) produces."));
            Assert.That(client.LastSystemPrompt, Does.Contain("----- end AGENTS.md -----"));
            Assert.That(client.SystemPrompts[0], Does.Contain("Avoid asking which colour fill(0, 80, 255) produces."));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public async Task Generate_WithEmptyRootAgentsFile_LeavesPromptUnchanged()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "syllabus.md"), "Equivalent fractions\n");
        await File.WriteAllTextAsync(Path.Combine(folder, "AGENTS.md"), "   \n");
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        try
        {
            await new QuizGenerationService(client).Generate(
                Request("Year 7 fractions", 3, materials: [MaterialSelection.Folder(folder)]),
                Settings);

            Assert.That(client.SystemPrompts[0], Does.Not.Contain("----- AGENTS.md -----"));
            Assert.That(client.CallCount, Is.EqualTo(2));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public void Generate_WithOversizedRootAgentsFile_DoesNotCallLlm()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "AGENTS.md"),
            new string('x', MaterialFolderTools.MaxAgentsFileBytes + 1));
        var client = new FakeLlmChatClient(MixedTypesJson());
        try
        {
            var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
                new QuizGenerationService(client).Generate(
                    Request("Fractions", 1, materials: [MaterialSelection.Folder(folder)]),
                    Settings));

            Assert.That(ex!.Message, Does.Contain("AGENTS.md"));
            Assert.That(ex.Message, Does.Contain("32 КБ"));
            Assert.That(client.CallCount, Is.EqualTo(0));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public async Task Generate_WithSmallMaterialsFolder_InlinesFileListAndKeepsSystemPromptStaticAcrossFolders()
    {
        using var folder1 = new TempDirectory();
        using var folder2 = new TempDirectory();
        await File.WriteAllTextAsync(folder1.File("syllabus.md"), "Equivalent fractions\n");
        await File.WriteAllTextAsync(folder1.File("AGENTS.md"), "Use short prompts.\n");
        await File.WriteAllTextAsync(folder2.File("different.md"), "Decimals\n");
        await File.WriteAllTextAsync(folder2.File("AGENTS.md"), "Use short prompts.\n");
        var client1 = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        var client2 = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));

        await new QuizGenerationService(client1).Generate(
            Request("Year 7 fractions", 3, materials: [MaterialSelection.Folder(folder1.Path)]),
            Settings);
        await new QuizGenerationService(client2).Generate(
            Request("Year 7 fractions", 3, materials: [MaterialSelection.Folder(folder2.Path)]),
            Settings);

        Assert.That(client1.SystemPrompts[0], Is.EqualTo(client2.SystemPrompts[0]));
        Assert.That(client1.UserPrompts[0], Is.Not.EqualTo(client2.UserPrompts[0]));
        var userPrompt1 = client1.UserPrompts[0].ReplaceLineEndings("\n");
        Assert.That(userPrompt1, Does.Contain("Files in materials folder"));
        Assert.That(userPrompt1, Does.Contain("questions).\n\nMaterials folder:"));
        Assert.That(userPrompt1, Does.Contain("syllabus.md (1 lines)\n\nQuestion plan"));
        Assert.That(userPrompt1, Does.Contain("syllabus.md"));
        Assert.That(client1.UserPrompts[0], Does.Not.Contain("different.md"));
        Assert.That(client2.UserPrompts[0], Does.Contain("different.md"));
        Assert.That(client2.UserPrompts[0], Does.Not.Contain("syllabus.md"));
        Assert.That(client1.UserPrompts[0], Does.Not.Contain("AGENTS.md"));
        Assert.That(client1.UserPrompts[0], Does.Not.Contain("Use short prompts."));
        Assert.That(client1.SystemPrompts[0], Does.Contain("Use short prompts."));
    }

    [Test]
    public async Task Generate_WithMaterialsFolder_SystemPromptInstructsParallelReadsAndStoppingAfterTwoEmptySearches()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(folder.File("syllabus.md"), "Equivalent fractions\n");
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));

        await new QuizGenerationService(client).Generate(
            Request("Year 7 fractions", 3, materials: [MaterialSelection.Folder(folder.Path)]),
            Settings);

        Assert.That(client.SystemPrompts[0], Does.Contain("skip if the file list is already in the user message"));
        Assert.That(client.SystemPrompts[0], Does.Contain("batch independent read_file calls in parallel"));
        Assert.That(client.SystemPrompts[0], Does.Contain("up to 400 lines"));
        Assert.That(
            client.SystemPrompts[0],
            Does.Contain("If two searches return no relevant matches for the topic, stop calling tools and write the quiz from the topic directly."));
        Assert.That(client.UserPrompts[0], Does.Contain("syllabus.md"));
    }

    [Test]
    public void VariantBuildPrompts_WithMaterials_IncludeInlineListAndSearchGuidance()
    {
        var question = new QuestionContent(
            Guid.NewGuid(),
            "Чему равно 2+2?",
            QuestionType.OpenText,
            "4",
            Array.Empty<ChoiceContent>());
        var slots = new List<(int Index, QuestionContent Question)> { (0, question) };

        var system = QuizVariantService.BuildSystemPrompt(hasMaterials: true, teacherInstructions: null);
        var user = QuizVariantService.BuildUserPrompt(
            "Title",
            slots,
            hasMaterials: true,
            materialFilesSummary: "syllabus.md\nnotes.txt");

        Assert.That(system, Does.Contain("If two searches return no relevant matches"));
        Assert.That(system, Does.Contain("stop searching and work from the source questions alone"));
        Assert.That(system, Does.Contain("up to 400 lines"));
        Assert.That(user, Does.Contain("syllabus.md"));
        Assert.That(user, Does.Contain("notes.txt"));
        Assert.That(user, Does.Contain("Keep terms and notation from those files."));
    }

    [Test]
    public async Task Generate_WithOversizedMaterialsFolder_OmitsInlineFileListFromUserPrompt()
    {
        using var folder = new TempDirectory();
        for (var index = 0; index <= MaterialFolderTools.MaxInlineFiles; index++)
        {
            await File.WriteAllTextAsync(folder.File($"file{index:D3}.md"), "x");
        }

        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));

        await new QuizGenerationService(client).Generate(
            Request("Year 7 fractions", 3, materials: [MaterialSelection.Folder(folder.Path)]),
            Settings);

        Assert.That(client.UserPrompts[0], Does.Contain("Materials folder: available via list_files, grep, and read_file."));
        Assert.That(client.UserPrompts[0], Does.Contain("Names, terms, and notation in the questions come from those lines."));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Files in materials folder"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("file000.md"));
    }

    [Test]
    public async Task CreateVariant_WithMaterialsFolder_InlinesFileListInUserPrompt()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(folder.File("syllabus.md"), "Арифметика\n");
        var source = new QuizContent(
            Guid.NewGuid(),
            "Сложение",
            "AAAA2B",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Чему равно 2+2?",
                    QuestionType.OpenText,
                    "4",
                    Array.Empty<ChoiceContent>())
            ]);
        const string variantJson = """
            { "title": "Вариант", "questions": [{ "prompt": "Чему равно 3+3?", "type": "open-text", "acceptedAnswer": "6" }] }
            """;
        var client = new FakeLlmChatClient(variantJson, OkAuditJson(1));

        var result = await new QuizVariantService(client).CreateVariant(
            new QuizVariantRequest(source, Materials: [MaterialSelection.Folder(folder.Path)]),
            Settings);

        Assert.That(result.Quiz.Questions[0].Prompt, Is.EqualTo("Чему равно 3+3?"));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[0], Does.Contain("Files in materials folder"));
        Assert.That(client.UserPrompts[0], Does.Contain("syllabus.md"));
        Assert.That(client.UserPrompts[0], Does.Contain("Keep terms and notation from those files."));
        Assert.That(client.SystemPrompts[0], Does.Contain("stop searching and work from the source questions alone"));
    }
    [Test]
    public async Task Generate_WithoutMaterials_IncludesDomainPedagogyRules()
    {
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));

        await new QuizGenerationService(client).Generate(Request("Year 7 fractions", 3), Settings);

        Assert.That(client.SystemPrompts[0], Does.Contain("fill(0, 80, 255)"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Была выполнена программа"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("StepInDev"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("is_free_left"));
        // The audit prompt (second call) carries the same pedagogy rules.
        Assert.That(client.SystemPrompts[1], Does.Contain("fill(0, 80, 255)"));
        Assert.That(client.SystemPrompts[1], Does.Contain("Была выполнена программа"));
        // Crossword prompts must not gain the quiz-only rules.
        var words = CrosswordLlmService.BuildWordsSystemPrompt(hasMaterials: false, teacherInstructions: null);
        var clues = CrosswordLlmService.BuildCluesSystemPrompt(hasMaterials: true, teacherInstructions: null);
        Assert.That(words, Does.Not.Contain("Была выполнена программа"));
        Assert.That(clues, Does.Not.Contain("fill(0, 80, 255)"));
        Assert.That(QuizVariantService.BuildSystemPrompt(hasMaterials: false, teacherInstructions: null),
            Does.Contain("Была выполнена программа"));
    }

    [Test]
    public async Task Generate_WithBuiltInPack_AttachesToolsAndInlinesVirtualPaths()
    {
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3)) { ExecuteListFiles = true };

        await new QuizGenerationService(client).Generate(
            Request("Year 7 fractions", 3, materials: [MaterialSelection.BuiltIn("stepindev")]),
            Settings);

        Assert.That(client.ToolsPerCall[0], Is.Not.Null);
        Assert.That(client.UserPrompts[0], Does.Contain("StepInDev/Основы Python.txt"));
        Assert.That(client.LastToolResult, Does.Contain("StepInDev/Основы Python.txt"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Была выполнена программа"));
    }

}
