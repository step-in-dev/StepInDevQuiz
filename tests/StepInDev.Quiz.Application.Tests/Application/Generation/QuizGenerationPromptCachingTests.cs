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
        var challengeAll = await CaptureAsync(new QuizGenerationRequest(
            "Decimals",
            20,
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.All));

        Assert.That(challengeAll.SystemPrompt, Is.EqualTo(baseline.SystemPrompt));
        Assert.That(challengeAll.UserPrompt, Is.Not.EqualTo(baseline.UserPrompt));
        Assert.That(baseline.UserPrompt, Does.Contain("Difficulty: Easy"));
        Assert.That(challengeAll.UserPrompt, Does.Contain("Difficulty: Challenge"));
        Assert.That(baseline.UserPrompt, Does.Contain("Use only \"single-choice\" questions"));
        Assert.That(challengeAll.UserPrompt, Does.Contain("do not use only one of them"));
        Assert.That(baseline.UserPrompt, Does.Contain("Number of questions: 5 (return exactly 5 questions)"));
        Assert.That(challengeAll.UserPrompt, Does.Contain("Number of questions: 20 (return exactly 20 questions)"));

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
                20,
                QuizGenerationDifficulty.Challenge,
                QuizGenerationQuestionTypes.All,
                [MaterialSelection.Folder(folder)]));

            Assert.That(materialsChallenge.SystemPrompt, Is.EqualTo(materialsBaseline.SystemPrompt));
            Assert.That(materialsBaseline.SystemPrompt, Is.Not.EqualTo(baseline.SystemPrompt));
            Assert.That(materialsBaseline.SystemPrompt, Does.Contain("----- AGENTS.md -----"));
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
            7,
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
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        await new QuizGenerationService(client).Generate(request, Settings);
        return (client.SystemPrompts[0], client.UserPrompts[0], client.SystemPrompts[1]);
    }
}
