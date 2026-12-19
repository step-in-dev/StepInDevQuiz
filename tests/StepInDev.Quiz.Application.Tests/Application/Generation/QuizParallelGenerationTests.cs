using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizParallelGenerationTests
{
    private static readonly string[] DraftThenAuditLabels = ["Draft", "Audit"];

    [Test]
    public async Task Generate_TenQuestions_RunsBlueprintThenParallelDraftAndShardedAudit()
    {
        var client = new RoutingGenerationChatClient();
        var generated = await new QuizGenerationService(client).Generate(Request("Fractions", 10), Settings);

        Assert.That(generated.Title, Is.EqualTo("Planned quiz"));
        Assert.That(generated.Questions, Has.Count.EqualTo(10));
        Assert.That(client.SessionLabelsPerCall[0], Is.EqualTo("Blueprint"));
        Assert.That(client.ReasoningEffortsPerCall[0], Is.EqualTo(LlmReasoningEffort.Low));
        Assert.That(client.ToolsPerCall[0], Is.Null);
        Assert.That(client.SystemPrompts[0], Does.Contain("Question form planning:"));
        Assert.That(client.SystemPrompts[0], Does.Contain("- Predict:"));
        Assert.That(client.SystemPrompts[0], Does.Contain("- Disagree:"));
        Assert.That(client.SystemPrompts[0], Does.Contain("- Apply:"));
        Assert.That(client.SystemPrompts[0], Does.Contain("- Choose the one that works:"));
        Assert.That(client.SystemPrompts[0], Does.Contain("- Matching:"));
        Assert.That(client.SystemPrompts[0], Does.Contain("number, word, operator, flag, or menu name"));
        Assert.That(client.SystemPrompts[0], Does.Contain("calculation, or passage consequence"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("painted count"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("paint()"));
        Assert.That(client.SystemPrompts[0], Does.Contain("never ask students to guess or name a colour"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Была выполнена программа"));
        Assert.That(client.UserPrompts[0], Does.Contain("a few simple lines"));
        Assert.That(client.UserPrompts[0], Does.Contain("At most one question may use a fair edge"));
        Assert.That(client.UserPrompts[0], Does.Contain("Target tiers: 1 (recall), 2 (apply), and 3 (multi-step)"));
        Assert.That(client.UserPrompts[0], Does.Contain("Assign a distinct focus to each planned slot."));
        Assert.That(client.UserPrompts[0], Does.Contain("Use only the forms and types named in the question plan."));

        var draftIndexes = Indexes(client, label => label is not null && label.StartsWith("Draft ", StringComparison.Ordinal));
        Assert.That(draftIndexes, Has.Count.EqualTo(3));
        foreach (var index in draftIndexes)
        {
            Assert.That(client.ReasoningEffortsPerCall[index], Is.EqualTo(LlmReasoningEffort.Low));
            Assert.That(client.ToolsPerCall[index], Is.Null);
            Assert.That(client.ProgressPerCall[index], Is.Null);
        }

        var prefixes = draftIndexes
            .Select(index => Prefix(client.UserPrompts[index]))
            .Distinct()
            .ToList();
        Assert.That(prefixes, Has.Count.EqualTo(1));
        Assert.That(client.UserPrompts[draftIndexes[0]], Does.Contain("focus 1"));
        Assert.That(client.UserPrompts[draftIndexes[0]], Does.Contain("Total quiz size: 10 questions"));
        Assert.That(client.UserPrompts[draftIndexes[0]], Does.Contain("Follow the Full quiz blueprint."));
        Assert.That(client.UserPrompts[draftIndexes[0]], Does.Not.Contain("do not use only one of them"));
        Assert.That(client.UserPrompts[draftIndexes[0]], Does.Not.Contain("When the requested question count is greater than 1"));
        Assert.That(client.UserPrompts[draftIndexes[0]], Does.Not.Contain("Follow the question plan."));
        Assert.That(client.UserPrompts[draftIndexes[0]], Does.Not.Contain("Question plan (write the questions in this order"));
        Assert.That(client.SystemPrompts[0], Does.Contain("do not assign the same code pattern or mistake to two slots"));
        Assert.That(client.SystemPrompts[0], Does.Contain("same language as the topic"));
        Assert.That(
            client.SystemPrompts[draftIndexes[0]],
            Does.Contain("same language as the teacher's topic text under \"Topic and focus\""));
        Assert.That(
            client.SystemPrompts[draftIndexes[0]],
            Does.Contain("Write prompts, choice text, and matching meanings"));
        Assert.That(
            client.SystemPrompts[draftIndexes[0]],
            Does.Not.Contain("Write title, prompts, choice text, and matching meanings"));
        Assert.That(
            client.SystemPrompts[draftIndexes[0]],
            Does.Contain("The Full quiz blueprint names the job."));
        Assert.That(
            client.SystemPrompts[draftIndexes[0]],
            Does.Not.Contain("The question plan names the job."));
        Assert.That(
            client.SystemPrompts[draftIndexes[0]],
            Does.Contain("Follow the Full quiz blueprint in the user message in order"));
        Assert.That(
            client.SystemPrompts[draftIndexes[0]],
            Does.Contain("Return exactly the assigned number of questions."));
        Assert.That(
            client.SystemPrompts[draftIndexes[0]],
            Does.Not.Contain("Follow the question plan in the user message"));
        Assert.That(
            client.SystemPrompts[draftIndexes[0]],
            Does.Not.Contain("Return exactly the requested number of questions."));
        Assert.That(
            client.SystemPrompts[draftIndexes[0]],
            Does.Not.Contain("You generate additional school quiz questions"));

        var auditIndexes = Indexes(client, label => label is not null && label.StartsWith("Audit ", StringComparison.Ordinal));
        Assert.That(auditIndexes, Has.Count.EqualTo(3));
        foreach (var index in auditIndexes)
        {
            Assert.That(client.ReasoningEffortsPerCall[index], Is.EqualTo(LlmReasoningEffort.Medium));
            Assert.That(client.UserPrompts[index], Does.Contain("Questions to audit:"));
            Assert.That(client.UserPrompts[index], Does.Contain("Question 1?"));
            Assert.That(client.UserPrompts[index], Does.Contain("Question 10?"));
            Assert.That(client.UserPrompts[index], Does.Contain("Audit scope: audit ONLY question numbers"));
            Assert.That(client.SystemPrompts[index], Does.Contain("Audit the questions the user message assigns"));
            Assert.That(client.SystemPrompts[index], Does.Not.Contain("Audit every question in the list"));
        }
    }

    [Test]
    public async Task Generate_TwentyQuestions_UsesFiveDraftAndAuditShards()
    {
        var client = new RoutingGenerationChatClient();
        await new QuizGenerationService(client).Generate(Request("Fractions", 20), Settings);

        Assert.That(Indexes(client, label => label is not null && label.StartsWith("Draft ", StringComparison.Ordinal)), Has.Count.EqualTo(5));
        Assert.That(Indexes(client, label => label is not null && label.StartsWith("Audit ", StringComparison.Ordinal)), Has.Count.EqualTo(5));
    }

    [Test]
    public async Task Generate_BlueprintSystemPrompt_IsIdenticalAcrossDifficultyAndCount()
    {
        var easy = new RoutingGenerationChatClient();
        await new QuizGenerationService(easy).Generate(
            new QuizGenerationRequest("Fractions", 10, QuizGenerationDifficulty.Easy, QuizGenerationQuestionTypes.All),
            Settings);
        var challenge = new RoutingGenerationChatClient();
        await new QuizGenerationService(challenge).Generate(
            new QuizGenerationRequest("Decimals", 20, QuizGenerationDifficulty.Challenge, QuizGenerationQuestionTypes.All),
            Settings);

        Assert.That(easy.SessionLabelsPerCall[0], Is.EqualTo("Blueprint"));
        Assert.That(challenge.SessionLabelsPerCall[0], Is.EqualTo("Blueprint"));
        Assert.That(challenge.SystemPrompts[0], Is.EqualTo(easy.SystemPrompts[0]));
        Assert.That(challenge.UserPrompts[0], Is.Not.EqualTo(easy.UserPrompts[0]));
        Assert.That(easy.UserPrompts[0], Does.Contain("Do not use edge cases"));
        Assert.That(challenge.UserPrompts[0], Does.Contain("One nested loop or condition is allowed"));
    }

    [Test]
    public async Task Generate_ThirtyQuestions_UsesFiveItemDraftChunks()
    {
        var client = new RoutingGenerationChatClient();
        var generated = await new QuizGenerationService(client).Generate(Request("Fractions", 30), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(30));
        Assert.That(Indexes(client, label => label is not null && label.StartsWith("Draft ", StringComparison.Ordinal)), Has.Count.EqualTo(6));
        Assert.That(client.SessionLabelsPerCall, Does.Contain("Draft 1–5"));
        Assert.That(client.SessionLabelsPerCall, Does.Contain("Draft 26–30"));
    }

    [Test]
    public async Task Generate_RepairsInvalidBlueprintOnce()
    {
        var failures = 1;
        var client = new RoutingGenerationChatClient
        {
            Override = (_, _, options) =>
            {
                if (options?.SessionLabel == "Blueprint" && failures > 0)
                {
                    failures--;
                    return """{"title":"Planned quiz","slots":[]}""";
                }

                return null;
            }
        };

        var generated = await new QuizGenerationService(client).Generate(Request("Fractions", 10), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(10));
        Assert.That(client.SessionLabelsPerCall.Count(label => label == "Blueprint"), Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_RepairsOnlyTheFailedDraftChunk()
    {
        var client = new RoutingGenerationChatClient
        {
            InvalidChunkSessionLabel = "Draft 1–4",
            InvalidChunkFailuresRemaining = 1
        };

        var generated = await new QuizGenerationService(client).Generate(Request("Fractions", 10), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(10));
        Assert.That(client.SessionLabelsPerCall.Count(label => label == "Draft 1–4"), Is.EqualTo(2));
        Assert.That(client.SessionLabelsPerCall.Count(label => label == "Draft 5–7"), Is.EqualTo(1));
        Assert.That(client.SessionLabelsPerCall.Count(label => label == "Blueprint"), Is.EqualTo(1));
    }

    [Test]
    public async Task GenerateAdditionalQuestions_EightQuestions_IncludesExistingContextWithoutTitle()
    {
        var existing = new QuizContent(
            Guid.NewGuid(),
            "Дроби",
            "AAAA2B",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            [new QuestionContent(Guid.NewGuid(), "Чему равна половина?", QuestionType.OpenText, "0.5", [], 1)]);
        var client = new RoutingGenerationChatClient();

        var generated = await new QuizGenerationService(client).GenerateAdditionalQuestions(
            new QuizQuestionAdditionRequest(
                existing,
                "Ещё дроби",
                8,
                QuizGenerationDifficulty.OnLevel,
                QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(8));
        Assert.That(client.SessionLabelsPerCall[0], Is.EqualTo("Blueprint"));
        Assert.That(client.ReasoningEffortsPerCall[0], Is.EqualTo(LlmReasoningEffort.Low));
        Assert.That(client.UserPrompts[0], Does.Contain("Existing quiz title: Дроби"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Do not include a title field."));
        Assert.That(client.SystemPrompts[0], Does.Contain("same language as the existing quiz and the additional focus"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Do not assign a focus that repeats or paraphrases an existing question"));
        Assert.That(client.SystemPrompts[0], Does.Contain("""{"slots":[{"number":1,"focus":"one-line focus"}]}"""));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("\"title\":\"...\""));
        Assert.That(client.UserPrompts, Has.Some.Contain("Existing quiz title: Дроби"));
        Assert.That(client.SystemPrompts, Has.Some.Contain("Do not repeat or paraphrase existing questions"));
        Assert.That(client.SystemPrompts, Has.Some.Contain("You generate additional school quiz questions"));
        Assert.That(client.SystemPrompts, Has.Some.Contain("same language as the existing quiz"));
    }

    [Test]
    public async Task CreateVariant_TenTextSlots_RewritesInParallel()
    {
        var questions = Enumerable.Range(1, 10)
            .Select(number => new QuestionContent(
                Guid.NewGuid(),
                $"Source {number}?",
                QuestionType.OpenText,
                "term",
                [],
                1))
            .ToArray();
        var source = new QuizContent(
            Guid.NewGuid(),
            "Source quiz",
            "AAAA2B",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            questions);
        var client = new RoutingGenerationChatClient();

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(result.Quiz.Questions, Has.Count.EqualTo(10));
        Assert.That(client.SessionLabelsPerCall, Does.Contain("Variant 1–4"));
        Assert.That(client.SessionLabelsPerCall, Does.Contain("Variant 5–7"));
        Assert.That(client.SessionLabelsPerCall, Does.Contain("Variant 8–10"));
        Assert.That(client.UserPrompts, Has.Some.Contain("Source 1?"));
        Assert.That(client.UserPrompts, Has.Some.Contain("Source 10?"));
        Assert.That(client.SessionLabelsPerCall, Does.Not.Contain("Variant research"));
        var titledChunk = client.UserPrompts.First(prompt => prompt.Contains("Include a non-empty", StringComparison.Ordinal));
        Assert.That(titledChunk, Does.Contain("Return { \"title\": \"...\", \"questions\": [...] }"));
    }

    [Test]
    public async Task CreateVariant_TenTextSlotsWithImage_PreservesImageAndRewritesInParallel()
    {
        var imageId = new string('a', QuizImage.IdLength);
        var questions = Enumerable.Range(1, 10)
            .Select(number => new QuestionContent(
                Guid.NewGuid(),
                $"Source {number}?",
                QuestionType.OpenText,
                "term",
                [],
                1))
            .ToList();
        questions.Insert(
            4,
            new QuestionContent(
                Guid.NewGuid(),
                "Что на рисунке?",
                QuestionType.OpenText,
                "term",
                [],
                1,
                ImageId: imageId));
        var source = new QuizContent(
            Guid.NewGuid(),
            "Source quiz",
            "AAAA2B",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            questions);
        var client = new RoutingGenerationChatClient();

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(result.CopiedImageQuestions, Is.EqualTo(1));
        Assert.That(result.Quiz.Questions, Has.Count.EqualTo(11));
        Assert.That(result.Quiz.Questions[4].Prompt, Is.EqualTo("Что на рисунке?"));
        Assert.That(result.Quiz.Questions[4].ImageId, Is.EqualTo(imageId));
        Assert.That(client.SessionLabelsPerCall, Does.Contain("Variant 1–4"));
        Assert.That(client.UserPrompts, Has.Some.Contain("Source 10?"));
        Assert.That(
            client.UserPrompts.Where(prompt => prompt.Contains("rewrite ONLY", StringComparison.Ordinal)),
            Has.All.Not.Contain("Что на рисунке?"));
    }

    [Test]
    public async Task CreateVariant_TenTextSlotsWithMaterials_RunsResearchThenParallelChunks()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stepindev-variant-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "notes.md"), "Primary textbook about fractions.\n");
        await File.WriteAllTextAsync(Path.Combine(folder, "AGENTS.md"), "Keep classroom wording.\n");
        try
        {
            var questions = Enumerable.Range(1, 10)
                .Select(number => new QuestionContent(
                    Guid.NewGuid(),
                    $"Source {number}?",
                    QuestionType.OpenText,
                    "term",
                    [],
                    1))
                .ToArray();
            var source = new QuizContent(
                Guid.NewGuid(),
                "Source quiz",
                "AAAA2B",
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                questions);
            var client = new RoutingGenerationChatClient { ReadFileOnTools = true };

            var result = await new QuizVariantService(client).CreateVariant(
                new QuizVariantRequest(source, [MaterialSelection.Folder(folder)]),
                Settings);

            Assert.That(result.Quiz.Title, Is.EqualTo("Variant title"));
            Assert.That(result.Quiz.Questions, Has.Count.EqualTo(10));
            Assert.That(client.SessionLabelsPerCall[0], Is.EqualTo("Variant research"));
            Assert.That(client.ReasoningEffortsPerCall[0], Is.EqualTo(LlmReasoningEffort.Low));
            Assert.That(client.ToolsPerCall[0], Is.Not.Null);
            Assert.That(client.SystemPrompts[0], Does.Contain("----- AGENTS.md -----"));
            Assert.That(client.SystemPrompts[0], Does.Contain("Keep classroom wording."));
            Assert.That(client.SystemPrompts[0], Does.Contain("inspect only that file"));
            Assert.That(client.SystemPrompts[0], Does.Contain("400 lines or fewer"));
            Assert.That(client.SystemPrompts[0], Does.Contain("same language as the source quiz"));
            Assert.That(client.SystemPrompts[0], Does.Contain("materialFiles lists the materials files you actually used"));
            Assert.That(client.UserPrompts[0], Does.Contain("Do not rewrite the questions yet."));
            Assert.That(client.UserPrompts[0], Does.Contain("read-only context for terms, notation, and facts"));
            Assert.That(client.UserPrompts[0], Does.Not.Contain("Rewrite each question below into a parallel item"));
            Assert.That(client.UserPrompts[0], Does.Not.Contain("matches this length and order"));
            var chunkSystem = client.SystemPrompts.First(prompt => prompt.Contains("assigned number of questions", StringComparison.Ordinal));
            Assert.That(chunkSystem, Does.Contain("materials excerpts in the user message"));
            Assert.That(chunkSystem, Does.Not.Contain("\"title\": \"Quiz title\""));
            Assert.That(chunkSystem, Does.Not.Contain("The source questions are the only reference"));
            Assert.That(chunkSystem, Does.Not.Contain("Return the exact requested count"));
            Assert.That(chunkSystem, Does.Not.Contain("title and every prompt must be non-empty"));
            var agentsAt = chunkSystem.IndexOf("----- AGENTS.md -----", StringComparison.Ordinal);
            var excerptsAt = chunkSystem.IndexOf("materials excerpts in the user message", StringComparison.Ordinal);
            Assert.That(excerptsAt, Is.GreaterThanOrEqualTo(0));
            Assert.That(agentsAt, Is.GreaterThan(excerptsAt));
            var chunk = client.UserPrompts.First(prompt => prompt.Contains("rewrite ONLY", StringComparison.Ordinal));
            Assert.That(chunk, Does.Contain("Total questions to rewrite: 10 (rewrite only your assigned subset below)."));
            Assert.That(chunk, Does.Not.Contain("Number of questions to rewrite: 10"));
            Assert.That(chunk, Does.Not.Contain("matches this length and order"));
            Assert.That(chunk, Does.Contain("Primary textbook about fractions."));
            Assert.That(client.SessionLabelsPerCall, Does.Contain("Variant 1–4"));
            Assert.That(
                client.UserPrompts.Where(prompt => prompt.Contains("rewrite ONLY", StringComparison.Ordinal)),
                Has.All.Not.Contain("Include a non-empty"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public async Task Generate_FiveQuestions_KeepsSingleDraftAndSingleAudit()
    {
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        await new QuizGenerationService(client).Generate(Request("Fractions", 5), Settings);

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.SessionLabelsPerCall, Is.EqualTo(DraftThenAuditLabels));
    }

    [Test]
    public async Task Generate_SevenQuestions_KeepsSingleDraftAndShardsAudit()
    {
        var client = new RoutingGenerationChatClient();
        await new QuizGenerationService(client).Generate(Request("Fractions", 7), Settings);

        Assert.That(client.SessionLabelsPerCall[0], Is.EqualTo("Draft"));
        Assert.That(client.SessionLabelsPerCall.Count(label => label is not null && label.StartsWith("Audit ", StringComparison.Ordinal)), Is.EqualTo(2));
        Assert.That(client.SessionLabelsPerCall, Does.Not.Contain("Blueprint"));
    }

    [Test]
    public async Task Generate_FiltersOffTopicMaterialExcerptsUsingBlueprintFiles()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stepindev-parallel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "notes.md"), "Primary textbook about fractions.\n");
        await File.WriteAllTextAsync(Path.Combine(folder, "other.md"), "Off-topic sibling course.\n");
        try
        {
            var client = new RoutingGenerationChatClient { ReadFileOnTools = true, ReadFileArguments = """{"path":"notes.md"}""" };
            var wrapping = new TwoFileReadClient(client);
            await new QuizGenerationService(wrapping).Generate(
                Request("Fractions", 8, materials: [MaterialSelection.Folder(folder)]),
                Settings);

            var draft = wrapping.UserPrompts.First(prompt => prompt.Contains("Assignment: write ONLY", StringComparison.Ordinal));
            Assert.That(draft, Does.Contain("Primary textbook about fractions."));
            Assert.That(draft, Does.Not.Contain("Off-topic sibling course."));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public async Task Generate_PartialAuditChunkFailure_KeepsOtherChunkResults()
    {
        var client = new RoutingGenerationChatClient
        {
            FailSessionLabel = "Audit 5–7",
            Override = (_, _, options) =>
                options?.SessionLabel == "Audit 1–4"
                    ? FixedOpenTextAuditJson(1, "Rewritten by the first audit shard?", "1")
                    : null
        };
        var generated = await new QuizGenerationService(client).Generate(Request("Fractions", 10), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(10));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Rewritten by the first audit shard?"));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("1"));
        Assert.That(client.SessionLabelsPerCall, Does.Contain("Audit 1–4"));
        Assert.That(client.SessionLabelsPerCall, Does.Contain("Audit 8–10"));
    }

    [Test]
    [CancelAfter(5000)]
    public async Task Generate_FailedDraftShard_CancelsSiblingDrafts()
    {
        var client = new SlowSiblingDraftClient();
        var error = Assert.ThrowsAsync<QuizGenerationException>(
            () => new QuizGenerationService(client).Generate(Request("Fractions", 10), Settings));

        Assert.That(error!.Message, Is.EqualTo("shard failed"));
        Assert.That(client.CancelledSiblings, Is.GreaterThan(0));
        Assert.That(client.SessionLabelsPerCall, Does.Not.Contain("Audit 1–4"));
    }

    private static List<int> Indexes(RoutingGenerationChatClient client, Func<string?, bool> predicate)
    {
        var indexes = new List<int>();
        for (var index = 0; index < client.SessionLabelsPerCall.Count; index++)
        {
            if (predicate(client.SessionLabelsPerCall[index]))
            {
                indexes.Add(index);
            }
        }

        return indexes;
    }

    private static string Prefix(string prompt)
    {
        var marker = prompt.IndexOf("Assignment: write ONLY questions", StringComparison.Ordinal);
        return marker < 0 ? prompt : prompt[..marker];
    }

    private sealed class TwoFileReadClient(RoutingGenerationChatClient inner) : ILlmChatClient
    {
        public List<string> UserPrompts => inner.UserPrompts;

        public async Task<string> CompleteJsonAsync(
            string systemPrompt,
            string userPrompt,
            LlmSettings settings,
            LlmChatCallOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            if (options?.Tools is { } tools)
            {
                await tools.ExecuteAsync("read_file", """{"path":"notes.md"}""", cancellationToken);
                await tools.ExecuteAsync("read_file", """{"path":"other.md"}""", cancellationToken);
            }

            return await inner.CompleteJsonAsync(systemPrompt, userPrompt, settings, options, cancellationToken);
        }
    }

    private sealed class SlowSiblingDraftClient : ILlmChatClient
    {
        private readonly RoutingGenerationChatClient _inner = new();

        public int CancelledSiblings;

        public List<string?> SessionLabelsPerCall => _inner.SessionLabelsPerCall;

        public async Task<string> CompleteJsonAsync(
            string systemPrompt,
            string userPrompt,
            LlmSettings settings,
            LlmChatCallOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var label = options?.SessionLabel;
            if (label == "Draft 5–7")
            {
                await Task.Delay(40, cancellationToken);
                throw new QuizGenerationException("shard failed");
            }

            if (label is not null && label.StartsWith("Draft ", StringComparison.Ordinal))
            {
                try
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    Interlocked.Increment(ref CancelledSiblings);
                    throw;
                }
            }

            return await _inner.CompleteJsonAsync(systemPrompt, userPrompt, settings, options, cancellationToken);
        }
    }
}
