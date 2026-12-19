using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizBlueprintPlannerPromptTests
{
    [Test]
    public async Task Generate_BlueprintSystemPrompt_StaysIdenticalWhenTypesMaterialsOrTopicChange()
    {
        var baseline = await CaptureBlueprintAsync(
            new QuizGenerationRequest("Fractions", 10, QuizGenerationDifficulty.Easy, QuizGenerationQuestionTypes.All));
        var singleChoice = await CaptureBlueprintAsync(
            new QuizGenerationRequest("Photosynthesis", 12, QuizGenerationDifficulty.OnLevel, QuizGenerationQuestionTypes.SingleChoice));

        Assert.That(singleChoice.SystemPrompt, Is.EqualTo(baseline.SystemPrompt));
        Assert.That(baseline.SystemPrompt, Does.Not.Contain("Fractions"));
        Assert.That(baseline.SystemPrompt, Does.Not.Contain("Photosynthesis"));
        Assert.That(baseline.SystemPrompt, Does.Not.Contain("Difficulty:"));
        Assert.That(baseline.SystemPrompt, Does.Not.Contain("Number of questions:"));
        Assert.That(singleChoice.UserPrompt, Is.Not.EqualTo(baseline.UserPrompt));

        var folder = Path.Combine(Path.GetTempPath(), "stepindev-blueprint-cache-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "notes.md"), "Primary textbook about fractions.\n");
        try
        {
            var materialsEasy = await CaptureBlueprintAsync(
                new QuizGenerationRequest(
                    "Fractions",
                    10,
                    QuizGenerationDifficulty.Easy,
                    QuizGenerationQuestionTypes.All,
                    [MaterialSelection.Folder(folder)]),
                readFileOnTools: true);
            var materialsChallenge = await CaptureBlueprintAsync(
                new QuizGenerationRequest(
                    "Decimals",
                    20,
                    QuizGenerationDifficulty.Challenge,
                    QuizGenerationQuestionTypes.SingleChoice,
                    [MaterialSelection.Folder(folder)]),
                readFileOnTools: true);

            Assert.That(materialsEasy.ReasoningEffort, Is.EqualTo(LlmReasoningEffort.Low));
            Assert.That(materialsEasy.HasTools, Is.True);
            Assert.That(materialsChallenge.SystemPrompt, Is.EqualTo(materialsEasy.SystemPrompt));
            Assert.That(materialsEasy.SystemPrompt, Is.Not.EqualTo(baseline.SystemPrompt));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public async Task Generate_TenQuestions_AssignPointsOff_OmitsBlueprintTargetTiers()
    {
        var captured = await CaptureBlueprintAsync(
            new QuizGenerationRequest(
                "Fractions",
                10,
                QuizGenerationDifficulty.OnLevel,
                QuizGenerationQuestionTypes.All,
                AssignPoints: false));

        Assert.That(captured.UserPrompt, Does.Not.Contain("Target tiers:"));
        Assert.That(captured.UserPrompt, Does.Contain("a few simple lines"));
        Assert.That(captured.UserPrompt, Does.Contain("Use only the forms and types named in the question plan."));
    }

    private static async Task<BlueprintCapture> CaptureBlueprintAsync(
        QuizGenerationRequest request,
        bool readFileOnTools = false)
    {
        var client = new RoutingGenerationChatClient { ReadFileOnTools = readFileOnTools };
        await new QuizGenerationService(client).Generate(request, Settings);
        Assert.That(client.SessionLabelsPerCall[0], Is.EqualTo("Blueprint"));
        return new BlueprintCapture(
            client.SystemPrompts[0],
            client.UserPrompts[0],
            client.ReasoningEffortsPerCall[0],
            client.ToolsPerCall[0] is not null);
    }

    private readonly record struct BlueprintCapture(
        string SystemPrompt,
        string UserPrompt,
        LlmReasoningEffort ReasoningEffort,
        bool HasTools);
}
