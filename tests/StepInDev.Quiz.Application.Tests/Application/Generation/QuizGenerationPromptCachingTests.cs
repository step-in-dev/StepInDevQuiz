using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizGenerationPromptCachingTests
{
    private const string CompactJsonRule =
        "Output compact minified JSON on a single line without indentation or extra whitespace outside string values";

    [Test]
    public async Task BuildSystemPrompt_IsIdenticalAcrossDifficultyQuestionTypesAndCount()
    {
        var baseline = await CaptureAsync(new QuizGenerationRequest(
            "Fractions",
            5,
            QuizGenerationDifficulty.Easy,
            QuizGenerationQuestionTypes.SingleChoice));
        var seven = await CaptureAsync(new QuizGenerationRequest(
            "Decimals",
            7,
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.All));

        Assert.That(seven.SystemPrompt, Is.EqualTo(baseline.SystemPrompt));
        Assert.That(seven.UserPrompt, Is.Not.EqualTo(baseline.UserPrompt));
        Assert.That(baseline.UserPrompt, Does.Contain("Difficulty: Easy"));
        Assert.That(seven.UserPrompt, Does.Contain("Difficulty: Challenge"));
        Assert.That(baseline.UserPrompt, Does.Contain("Use only \"single-choice\" questions"));
        Assert.That(seven.UserPrompt, Does.Contain("do not use only one of them"));
        Assert.That(baseline.UserPrompt, Does.Contain("Number of questions: 5 (return exactly 5 questions)"));
        Assert.That(seven.UserPrompt, Does.Contain("Number of questions: 7 (return exactly 7 questions)"));

        var sharded = new RoutingGenerationChatClient();
        await new QuizGenerationService(sharded).Generate(
            new QuizGenerationRequest("Decimals", 20, QuizGenerationDifficulty.Challenge, QuizGenerationQuestionTypes.All),
            Settings);
        var draftPrompts = sharded.UserPrompts
            .Where(prompt => prompt.Contains("Assignment: write ONLY questions", StringComparison.Ordinal))
            .ToList();
        Assert.That(draftPrompts, Has.Count.EqualTo(5));
        var prefixes = draftPrompts
            .Select(prompt => prompt[..prompt.IndexOf("Assignment: write ONLY questions", StringComparison.Ordinal)])
            .Distinct()
            .ToList();
        Assert.That(prefixes, Has.Count.EqualTo(1));
        Assert.That(draftPrompts[0], Does.Contain("Total quiz size: 20 questions (write only your assigned subset below)."));
        Assert.That(draftPrompts[0], Does.Not.Contain("return exactly 20 questions"));
        Assert.That(draftPrompts[0], Does.Contain("Follow the Full quiz blueprint."));
        Assert.That(
            draftPrompts[0].Split("Full quiz blueprint (write only the assigned slots", StringSplitOptions.None),
            Has.Length.EqualTo(2));
        Assert.That(draftPrompts[0], Does.Not.Contain("Question plan (write the questions in this order"));

        var folder = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "syllabus.md"), "Fractions\n");
        await File.WriteAllTextAsync(Path.Combine(folder, "AGENTS.md"), "Use short prompts.\n");
        try
        {
            var materialsBaseline = await CaptureAsync(new QuizGenerationRequest(
                "Fractions",
                5,
                QuizGenerationDifficulty.Easy,
                QuizGenerationQuestionTypes.SingleChoice,
                [MaterialSelection.Folder(folder)]));
            var materialsChallenge = await CaptureAsync(new QuizGenerationRequest(
                "Decimals",
                7,
                QuizGenerationDifficulty.Challenge,
                QuizGenerationQuestionTypes.All,
                [MaterialSelection.Folder(folder)]));

            Assert.That(materialsChallenge.SystemPrompt, Is.EqualTo(materialsBaseline.SystemPrompt));
            Assert.That(materialsBaseline.SystemPrompt, Is.Not.EqualTo(baseline.SystemPrompt));
            Assert.That(materialsBaseline.SystemPrompt, Does.Contain("----- AGENTS.md -----"));
            Assert.That(materialsBaseline.SystemPrompt, Does.Contain("inspect only that file"));
            Assert.That(materialsBaseline.SystemPrompt, Does.Contain("400 lines or fewer"));
            Assert.That(materialsBaseline.UserPrompt, Does.Contain("Difficulty: Easy"));
            Assert.That(materialsChallenge.UserPrompt, Does.Contain("Difficulty: Challenge"));
            Assert.That(materialsChallenge.UserPrompt, Is.Not.EqualTo(materialsBaseline.UserPrompt));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public async Task Prompts_RequestCompactMinifiedJson()
    {
        var generation = await CaptureAsync(new QuizGenerationRequest(
            "Fractions",
            1,
            QuizGenerationDifficulty.OnLevel,
            QuizGenerationQuestionTypes.All));

        Assert.That(generation.SystemPrompt, Does.Contain(CompactJsonRule));
        Assert.That(
            QuizVariantService.BuildSystemPrompt(hasMaterials: false, teacherInstructions: null),
            Does.Contain(CompactJsonRule));
        Assert.That(
            GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null),
            Does.Contain(CompactJsonRule));
        var otherGeneration = await CaptureAsync(new QuizGenerationRequest(
            "Decimals",
            5,
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.SingleChoice));
        Assert.That(otherGeneration.AuditorSystemPrompt, Is.EqualTo(generation.AuditorSystemPrompt));
        Assert.That(GeneratedQuizWritingRules.OrderAndMatchingStyle, Does.Contain("rewrite the steps.\n- Matching:"));
        Assert.That(
            CrosswordLlmService.BuildWordsSystemPrompt(hasMaterials: false, teacherInstructions: null),
            Does.Contain(CompactJsonRule));
        Assert.That(
            CrosswordLlmService.BuildCluesSystemPrompt(hasMaterials: false, teacherInstructions: null),
            Does.Contain(CompactJsonRule));
    }

    private static async Task<(string SystemPrompt, string UserPrompt, string AuditorSystemPrompt)> CaptureAsync(QuizGenerationRequest request)
    {
        var client = new RoutingGenerationChatClient();
        await new QuizGenerationService(client).Generate(request, Settings);
        var auditorIndex = client.SessionLabelsPerCall.FindIndex(label => label is not null && label.StartsWith("Audit", StringComparison.Ordinal));
        return (client.SystemPrompts[0], client.UserPrompts[0], client.SystemPrompts[auditorIndex]);
    }
}
