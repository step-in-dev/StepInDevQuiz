using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizGenerationPointsFallbackTests
{
    [TestCase(QuizGenerationDifficulty.Easy, 4, 2)]
    [TestCase(QuizGenerationDifficulty.OnLevel, 5, 3)]
    [TestCase(QuizGenerationDifficulty.Challenge, 5, 4)]
    public void ApplyGuardrails_CapsDraftPointsByDifficulty(
        QuizGenerationDifficulty difficulty,
        int draft,
        int expected)
    {
        Assert.That(
            GeneratedQuestionPointsRubric.ApplyGuardrails(draft, Open("stem", "4"), difficulty),
            Is.EqualTo(expected));
    }

    [TestCase(QuizGenerationDifficulty.Easy, 4, 2)]
    [TestCase(QuizGenerationDifficulty.OnLevel, 4, 3)]
    [TestCase(QuizGenerationDifficulty.Challenge, 5, 4)]
    public async Task Generate_AssignPoints_FallbackCapsDraftPointsWhenAuditorOmitsTier(
        QuizGenerationDifficulty difficulty,
        int draft,
        int expected)
    {
        var json = OpenTextQuiz(draft);
        var generated = await new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)))
            .Generate(new QuizGenerationRequest("T", 1, difficulty, QuizGenerationQuestionTypes.OpenText), Settings);

        Assert.That(generated.Questions[0].Points, Is.EqualTo(expected));
    }

    [Test]
    public async Task Generate_AssignPoints_RewriteWithoutTier_CapsDraftPoints()
    {
        var generated = await new QuizGenerationService(
                new FakeLlmChatClient(DuplicateChoiceQuiz(4), RewriteAuditJson))
            .Generate(Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice), Settings);

        Assert.That(generated.Questions[0].Points, Is.EqualTo(3));
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Paris", "Lyon", "Marseille"]));
    }

    [Test]
    public async Task Generate_AssignPoints_MultipleChoiceFloor_AppliesWhenAuditorOmitsTier()
    {
        const string quizJson = """
            {"title":"Fractions","questions":[{"prompt":"Select equivalent fractions.","type":"multiple-choice","points":1,"choices":[{"text":"2/4","isCorrect":true},{"text":"3/6","isCorrect":true},{"text":"1/3","isCorrect":false}]}]}
            """;
        var generated = await new QuizGenerationService(new FakeLlmChatClient(quizJson, OkAuditJson(1)))
            .Generate(Request("Fractions", 1, QuizGenerationQuestionTypes.MultipleChoice), Settings);

        Assert.That(generated.Questions[0].Points, Is.EqualTo(2));
    }

    [Test]
    public async Task AuditDraftsAsync_RejectedRewrite_KeepsOriginalAndCapsDraftPoints()
    {
        var question = Open("old stem", "4", points: 4);
        var slots = new[]
        {
            new QuizAuditDraftSlot(
                question,
                RawDraft: null,
                TargetType: QuestionType.OpenText,
                Points: 4,
                ValidationError: null,
                IsLongOpenTextFailure: false,
                IsPreservedImage: false)
        };
        var client = new FakeLlmChatClient(
            """{"results":[{"number":1,"ok":false,"reason":"x","prompt":"new stem","acceptedAnswer":"5"}]}""");

        var audited = await GeneratedQuizAuditor.AuditDraftsAsync(
            slots,
            client,
            Settings,
            new QuizAuditOptions(
                AcceptRewrite: (_, _) => false,
                CalibratePoints: true,
                Difficulty: QuizGenerationDifficulty.OnLevel));

        Assert.That(audited[0]!.Prompt, Is.EqualTo("old stem"));
        Assert.That(audited[0]!.Points, Is.EqualTo(3));
    }

    private static QuestionContent Open(string prompt, string answer, int points = 1) =>
        new(Guid.NewGuid(), prompt, QuestionType.OpenText, answer, [], points);

    private static string OpenTextQuiz(int points) =>
        $$"""{"title":"T","questions":[{"prompt":"Write one half as a decimal.","type":"open-text","acceptedAnswer":"0.5","points":{{points}}}]}""";

    private static string DuplicateChoiceQuiz(int points) =>
        $$"""{"title":"Capitals","questions":[{"prompt":"Pick one","type":"single-choice","points":{{points}},"choices":[{"text":"Paris","isCorrect":true},{"text":"paris","isCorrect":false},{"text":"Lyon","isCorrect":false}]}]}""";

    private const string RewriteAuditJson =
        """{"results":[{"number":1,"ok":false,"reason":"Duplicate choice text.","prompt":"Pick one","choices":[{"text":"Paris","isCorrect":true},{"text":"Lyon","isCorrect":false},{"text":"Marseille","isCorrect":false}]}]}""";
}
