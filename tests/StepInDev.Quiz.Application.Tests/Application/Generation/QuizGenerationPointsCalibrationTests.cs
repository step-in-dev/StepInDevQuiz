using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizGenerationPointsCalibrationTests
{
    private static readonly int[] DraftAscendingPoints = [1, 2, 3];

    [TestCase("recall", 1)]
    [TestCase("APPLY", 2)]
    [TestCase("  multi-step  ", 3)]
    [TestCase("multistep", 3)]
    [TestCase("multi_step", 3)]
    [TestCase("complex", 4)]
    public void TryParseTier_AcceptsCanonicalAndAliasNames(string raw, int expectedPoints)
    {
        Assert.That(GeneratedQuestionPointsRubric.TryParseTier(raw, out var tier), Is.True);
        Assert.That((int)tier, Is.EqualTo(expectedPoints));
        Assert.That(
            GeneratedQuestionPointsRubric.TryResolvePoints(raw, Open("stem", "4"), QuizGenerationDifficulty.Challenge),
            Is.EqualTo(expectedPoints));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    [TestCase("legendary")]
    public void TryResolvePoints_UnknownOrEmptyTier_ReturnsNull(string? raw)
    {
        Assert.That(GeneratedQuestionPointsRubric.TryParseTier(raw, out _), Is.False);
        Assert.That(
            GeneratedQuestionPointsRubric.TryResolvePoints(raw, Open("stem", "4"), QuizGenerationDifficulty.OnLevel),
            Is.Null);
    }

    [TestCase(QuizGenerationDifficulty.Easy, "multi-step", 2)]
    [TestCase(QuizGenerationDifficulty.Easy, "complex", 2)]
    [TestCase(QuizGenerationDifficulty.OnLevel, "complex", 3)]
    [TestCase(QuizGenerationDifficulty.Challenge, "complex", 4)]
    [TestCase(null, "complex", 3)]
    public void TryResolvePoints_CapsByDifficulty(
        QuizGenerationDifficulty? difficulty,
        string tier,
        int expected)
    {
        Assert.That(
            GeneratedQuestionPointsRubric.TryResolvePoints(tier, Open("stem", "4"), difficulty),
            Is.EqualTo(expected));
    }

    [Test]
    public void TryResolvePoints_MultipleChoiceWithTwoCorrect_FloorsRecallToTwo()
    {
        var multi = Multi("Pick all", ("2/4", true), ("3/6", true), ("1/3", false));
        var singleCorrect = Multi("Pick all", ("2/4", true), ("1/3", false), ("3/4", false));
        var single = Single("Pick one", "2/4", "1/3", "2/3");

        Assert.That(
            GeneratedQuestionPointsRubric.TryResolvePoints("recall", multi, QuizGenerationDifficulty.OnLevel),
            Is.EqualTo(2));
        Assert.That(
            GeneratedQuestionPointsRubric.TryResolvePoints("recall", singleCorrect, QuizGenerationDifficulty.OnLevel),
            Is.EqualTo(1));
        Assert.That(
            GeneratedQuestionPointsRubric.TryResolvePoints("recall", single, QuizGenerationDifficulty.OnLevel),
            Is.EqualTo(1));
        Assert.That(
            GeneratedQuestionPointsRubric.ApplyGuardrails(1, multi, QuizGenerationDifficulty.OnLevel),
            Is.EqualTo(2));
    }

    [Test]
    public void BuildQuestionPlan_AssignPointsOff_OmitsTarget()
    {
        var plan = QuizQuestionPlan.BuildQuestionPlan(
            10,
            QuizGenerationQuestionTypes.All,
            assignPoints: false);

        Assert.That(plan, Does.Not.Contain("target:"));
        Assert.That(plan, Does.Contain("1. Predict, open-text\n"));
        Assert.That(plan, Does.Contain("7. Matching, matching\n"));
    }

    [Test]
    public void BuildQuestionPlan_OnLevelTenQuestions_MatchesTargetSpread()
    {
        var plan = QuizQuestionPlan.BuildQuestionPlan(
            10,
            QuizGenerationQuestionTypes.All,
            difficulty: QuizGenerationDifficulty.OnLevel,
            assignPoints: true);

        Assert.That(plan.ReplaceLineEndings("\n"), Is.EqualTo("""
            1. Predict, open-text, target: apply (2 pts)
            2. Order, order, target: apply (2 pts)
            3. Diagnose, single-choice, target: apply (2 pts)
            4. Next step, single-choice, target: apply (2 pts)
            5. Apply, single-choice, target: apply (2 pts)
            6. Disagree, single-choice, target: multi-step (3 pts)
            7. Matching, matching, target: recall (1 pt)
            8. Choose the one that works, multiple-choice, target: multi-step (3 pts)
            9. Fill the gap, open-text, target: recall (1 pt)
            10. What changed, single-choice, target: multi-step (3 pts)
            """.ReplaceLineEndings("\n")));
        Assert.That(plan, Does.Not.Contain("complex"));
    }

    [Test]
    public void BuildQuestionPlan_Easy_UsesOnlyRecallAndApply()
    {
        var plan = QuizQuestionPlan.BuildQuestionPlan(
            10,
            QuizGenerationQuestionTypes.All,
            difficulty: QuizGenerationDifficulty.Easy,
            assignPoints: true);

        Assert.That(plan, Does.Contain("target: recall (1 pt)"));
        Assert.That(plan, Does.Contain("target: apply (2 pts)"));
        Assert.That(plan, Does.Not.Contain("multi-step"));
        Assert.That(plan, Does.Not.Contain("complex"));
        Assert.That(plan, Does.Contain("1. Predict, open-text, target: apply (2 pts)"));
        Assert.That(plan, Does.Contain("4. Next step, single-choice, target: recall (1 pt)"));
        Assert.That(plan, Does.Contain("7. Matching, matching, target: recall (1 pt)"));
    }

    [Test]
    public void BuildQuestionPlan_Challenge_KeepsRecallSlotsAndUsesComplex()
    {
        var plan = QuizQuestionPlan.BuildQuestionPlan(
            10,
            QuizGenerationQuestionTypes.All,
            difficulty: QuizGenerationDifficulty.Challenge,
            assignPoints: true);

        Assert.That(plan, Does.Contain("7. Matching, matching, target: recall (1 pt)"));
        Assert.That(plan, Does.Contain("1. Predict, open-text, target: multi-step (3 pts)"));
        Assert.That(plan, Does.Contain("8. Choose the one that works, multiple-choice, target: complex (4 pts)"));
        Assert.That(plan, Does.Contain("9. Fill the gap, open-text, target: apply (2 pts)"));
        Assert.That(plan, Does.Contain("10. What changed, single-choice, target: complex (4 pts)"));
    }

    [Test]
    public void BuildQuestionPlan_MatchingOnly_StaysRecall()
    {
        var plan = QuizQuestionPlan.BuildQuestionPlan(
            3,
            QuizGenerationQuestionTypes.Matching,
            difficulty: QuizGenerationDifficulty.Challenge,
            assignPoints: true);

        Assert.That(plan, Does.Contain("1. Matching, matching, target: recall (1 pt)"));
        Assert.That(plan, Does.Contain("3. Matching, matching, target: recall (1 pt)"));
        Assert.That(plan, Does.Not.Contain("apply"));
        Assert.That(plan, Does.Not.Contain("complex"));
    }

    [Test]
    public void BuildQuestionPlan_MultipleChoiceOnly_ScalesByDifficulty()
    {
        Assert.That(
            QuizQuestionPlan.BuildQuestionPlan(
                1,
                QuizGenerationQuestionTypes.MultipleChoice,
                difficulty: QuizGenerationDifficulty.Easy,
                assignPoints: true),
            Does.Contain("target: apply (2 pts)"));
        Assert.That(
            QuizQuestionPlan.BuildQuestionPlan(
                1,
                QuizGenerationQuestionTypes.MultipleChoice,
                difficulty: QuizGenerationDifficulty.OnLevel,
                assignPoints: true),
            Does.Contain("target: multi-step (3 pts)"));
        Assert.That(
            QuizQuestionPlan.BuildQuestionPlan(
                1,
                QuizGenerationQuestionTypes.MultipleChoice,
                difficulty: QuizGenerationDifficulty.Challenge,
                assignPoints: true),
            Does.Contain("target: complex (4 pts)"));
    }

    [Test]
    public void JsonShapeExample_AlignsFewShotPointsWithRubric()
    {
        var example = GeneratedQuizWritingRules.JsonShapeExample(includePoints: true);
        var document = GeneratedQuizParser.DeserializeDocument(example);

        Assert.That(
            document.Questions!.Select(question => question.Points).ToList(),
            Is.EqualTo(new List<int?> { 2, 3, 2, 2, 1 }));
        Assert.That(GeneratedQuizWritingRules.JsonShapeExample(includePoints: false), Does.Not.Contain("\"points\""));
    }

    [Test]
    public async Task Generate_AssignPoints_CalibratesOkItemsAndSortsByCalibratedPoints()
    {
        var client = new FakeLlmChatClient(
            MixedTypesJson(),
            TierAuditJson((1, "recall"), (2, "multi-step"), (3, "apply")));
        var generated = await new QuizGenerationService(client).Generate(Request("Year 7 fractions", 3), Settings);

        Assert.That(client.SystemPrompts[1], Does.Contain("Points tier calibration"));
        Assert.That(client.SystemPrompts[1], Does.Contain("\"tier\": \"recall\""));
        Assert.That(client.UserPrompts[0], Does.Contain("target:"));
        Assert.That(client.UserPrompts[1], Does.Contain("Difficulty: On-level — classify every item"));
        Assert.That(client.UserPrompts[1], Does.Not.Contain("\"points\""));
        Assert.That(client.UserPrompts[1], Does.Not.Contain("target:"));
        Assert.That(
            generated.Questions.Select(question => (question.Type, question.Points)).ToList(),
            Is.EqualTo(new List<(QuestionType, int)>
            {
                (QuestionType.SingleChoice, 1),
                (QuestionType.OpenText, 2),
                (QuestionType.MultipleChoice, 3)
            }));
    }

    [Test]
    public async Task Generate_AssignPoints_CalibratesRewrittenQuestionFromTier()
    {
        const string quizJson = """
            {
              "title": "Capitals",
              "questions": [
                {
                  "prompt": "Pick one",
                  "type": "single-choice",
                  "points": 4,
                  "choices": [
                    { "text": "Paris", "isCorrect": true },
                    { "text": "paris", "isCorrect": false },
                    { "text": "Lyon", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
        const string auditFix = """
            {"results":[{"number":1,"ok":false,"reason":"Duplicate choice text.","tier":"apply","prompt":"Pick one","choices":[{"text":"Paris","isCorrect":true},{"text":"Lyon","isCorrect":false},{"text":"Marseille","isCorrect":false}]}]}
            """;
        var generated = await new QuizGenerationService(new FakeLlmChatClient(quizJson, auditFix))
            .Generate(Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice), Settings);

        Assert.That(generated.Questions[0].Points, Is.EqualTo(2));
        Assert.That(generated.Questions[0].Choices.Select(choice => choice.Text), Is.EqualTo((string[])["Paris", "Lyon", "Marseille"]));
    }

    [Test]
    public async Task Generate_AssignPoints_FallsBackToDraftPointsWhenAuditorThrows()
    {
        var client = new FakeLlmChatClient(MixedTypesJson())
        {
            ExceptionOnCall = new InvalidOperationException("audit failed"),
            ExceptionAtCallNumbers = [2]
        };

        var generated = await new QuizGenerationService(client).Generate(Request("Year 7 fractions", 3), Settings);

        Assert.That(generated.Questions.Select(question => question.Points).ToList(), Is.EqualTo(DraftAscendingPoints));
    }

    [Test]
    public async Task Generate_AssignPoints_FallsBackToDraftPointsWhenAuditorOmitsResults()
    {
        var generated = await new QuizGenerationService(new FakeLlmChatClient(MixedTypesJson(), "{}"))
            .Generate(Request("Year 7 fractions", 3), Settings);

        Assert.That(generated.Questions.Select(question => question.Points).ToList(), Is.EqualTo(DraftAscendingPoints));
    }

    [Test]
    public async Task Generate_AssignPoints_FallsBackWhenTierMissingOrUnknown()
    {
        var omitted = await new QuizGenerationService(new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3)))
            .Generate(Request("Year 7 fractions", 3), Settings);
        var unknown = await new QuizGenerationService(
                new FakeLlmChatClient(MixedTypesJson(), TierAuditJson((1, "legendary"), (2, "nope"), (3, ""))))
            .Generate(Request("Year 7 fractions", 3), Settings);

        Assert.That(omitted.Questions.Select(question => question.Points).ToList(), Is.EqualTo(DraftAscendingPoints));
        Assert.That(unknown.Questions.Select(question => question.Points).ToList(), Is.EqualTo(DraftAscendingPoints));
    }

    [Test]
    public async Task Generate_AssignPointsOff_IgnoresAuditorTiers()
    {
        var client = new FakeLlmChatClient(
            MixedTypesJson(),
            TierAuditJson((1, "complex"), (2, "complex"), (3, "complex")));
        var generated = await new QuizGenerationService(client).Generate(
            new QuizGenerationRequest(
                "Year 7 fractions",
                3,
                QuizGenerationDifficulty.OnLevel,
                QuizGenerationQuestionTypes.All,
                AssignPoints: false),
            Settings);

        Assert.That(client.SystemPrompts[1], Does.Not.Contain("Points tier calibration"));
        Assert.That(client.UserPrompts[1], Does.Not.Contain("classify every item"));
        Assert.That(generated.Questions, Has.All.Property("Points").EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public async Task GenerateAdditionalQuestions_AssignPoints_IncludesExistingPointsAndCalibrates()
    {
        var existing = Quiz(
            "Дроби",
            Open("Write one half as a decimal.", "0.5"),
            Single("Which equals one half?", "2/4", "1/3", "2/3", points: 3));
        var client = new FakeLlmChatClient(
            AdditionalJson(4),
            TierAuditJson((1, "apply")));
        var generated = await new QuizGenerationService(client).GenerateAdditionalQuestions(
            Addition(existing),
            Settings);

        Assert.That(client.UserPrompts[0], Does.Contain("[1 pt] open-text: Write one half as a decimal."));
        Assert.That(client.UserPrompts[0], Does.Contain("[3 pts] single-choice: Which equals one half?"));
        Assert.That(client.UserPrompts[0], Does.Contain("target:"));
        Assert.That(client.UserPrompts[1], Does.Not.Contain("target:"));
        Assert.That(client.UserPrompts[1], Does.Not.Contain("[1 pt]"));
        Assert.That(client.UserPrompts[1], Does.Not.Contain("[3 pts]"));
        Assert.That(client.UserPrompts[1], Does.Contain("open-text: Write one half as a decimal."));
        Assert.That(client.SystemPrompts[1], Does.Contain("Points tier calibration"));
        Assert.That(generated.Questions[0].Points, Is.EqualTo(2));
    }

    [Test]
    public async Task GenerateAdditionalQuestions_AssignPointsOff_OmitsExistingPointsAndKeepsDefault()
    {
        var existing = Quiz(
            "Дроби",
            Single("Which equals one half?", "2/4", "1/3", "2/3", points: 3));
        var client = new FakeLlmChatClient(AdditionalJson(4), TierAuditJson((1, "complex")));
        var generated = await new QuizGenerationService(client).GenerateAdditionalQuestions(
            Addition(existing, assignPoints: false),
            Settings);

        Assert.That(client.UserPrompts[0], Does.Not.Contain("[3 pts]"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("[1 pt]"));
        Assert.That(client.SystemPrompts[1], Does.Not.Contain("Points tier calibration"));
        Assert.That(generated.Questions[0].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public async Task CreateVariant_DoesNotCalibrateAndPreservesSourcePoints()
    {
        var source = Quiz(
            "Дроби",
            Open("Чему равно 2+2?", "4", points: 2),
            Single("Какое равно 1/2?", "2/4", "1/3", "2/3", "3/4", points: 3));
        var client = new FakeLlmChatClient(VariantJson(), TierAuditJson((1, "complex"), (2, "complex")));
        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(client.SystemPrompts[1], Does.Not.Contain("Points tier calibration"));
        Assert.That(result.Quiz.Questions[0].Points, Is.EqualTo(2));
        Assert.That(result.Quiz.Questions[1].Points, Is.EqualTo(3));
    }

    [Test]
    public async Task AuditDraftsAsync_CalibratePointsWithSourceByIndex_KeepsDraftPoints()
    {
        var question = Open("stem", "4", points: 2);
        var slots = new[]
        {
            new QuizAuditDraftSlot(
                question,
                RawDraft: null,
                TargetType: QuestionType.OpenText,
                Points: 2,
                ValidationError: null,
                IsLongOpenTextFailure: false,
                IsPreservedImage: false)
        };
        var client = new FakeLlmChatClient(TierAuditJson((1, "complex")));

        var audited = await GeneratedQuizAuditor.AuditDraftsAsync(
            slots,
            client,
            Settings,
            new QuizAuditOptions(
                SourceByIndex: [question],
                CalibratePoints: true,
                Difficulty: QuizGenerationDifficulty.Challenge));

        Assert.That(client.SystemPrompts[0], Does.Not.Contain("Points tier calibration"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("classify every item"));
        Assert.That(audited[0]!.Points, Is.EqualTo(2));
    }

    [Test]
    public void AuditorSystemPrompt_CalibratePoints_StaysCompactAndCacheable()
    {
        var off = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null);
        var on = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null, calibratePoints: true);
        var onAgain = GeneratedQuizAuditor.BuildSystemPrompt(teacherInstructions: null, calibratePoints: true);

        Assert.That(off.Length, Is.LessThan(7_000));
        Assert.That(on.Length, Is.LessThan(8_000));
        Assert.That(onAgain, Is.EqualTo(on));
        Assert.That(on, Does.Contain("Points tier calibration"));
        Assert.That(on, Does.Contain("return only { \"number\": 1, \"ok\": true, \"tier\": \"recall\" }"));
        Assert.That(on, Does.Contain("\"number\":4,\"ok\":false,\"reason\":\"Descriptive term.\",\"tier\":\"recall\""));
        Assert.That(off, Does.Not.Contain("Points tier calibration"));
        Assert.That(off, Does.Not.Contain("\"tier\""));
    }

    [Test]
    public async Task Generate_EasyAndChallenge_ShareAuditorSystemPromptAndDifferInUserConstraint()
    {
        var easy = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        await new QuizGenerationService(easy).Generate(
            new QuizGenerationRequest("Fractions", 3, QuizGenerationDifficulty.Easy, QuizGenerationQuestionTypes.All),
            Settings);
        var challenge = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        await new QuizGenerationService(challenge).Generate(
            new QuizGenerationRequest(
                "Fractions",
                3,
                QuizGenerationDifficulty.Challenge,
                QuizGenerationQuestionTypes.All),
            Settings);

        Assert.That(easy.SystemPrompts[1], Is.EqualTo(challenge.SystemPrompts[1]));
        Assert.That(easy.UserPrompts[1], Does.Contain("Difficulty: Easy — classify every item using \"recall\" or \"apply\" only."));
        Assert.That(
            challenge.UserPrompts[1],
            Does.Contain("Difficulty: Challenge — classify every item using \"recall\", \"apply\", \"multi-step\", or \"complex\"."));
        Assert.That(easy.UserPrompts[1], Is.Not.EqualTo(challenge.UserPrompts[1]));
    }

    private static string TierAuditJson(params (int Number, string Tier)[] items)
    {
        var results = string.Join(
            ",",
            items.Select(item =>
                $$"""{"number":{{item.Number}},"ok":true,"tier":{{System.Text.Json.JsonSerializer.Serialize(item.Tier)}}}"""));
        return $$"""{"results":[{{results}}]}""";
    }

    private static QuizQuestionAdditionRequest Addition(QuizContent quiz, bool assignPoints = true) =>
        new(
            quiz,
            "More on mixed numbers",
            1,
            QuizGenerationDifficulty.OnLevel,
            QuizGenerationQuestionTypes.All,
            AssignPoints: assignPoints);

    private static QuizContent Quiz(string title, params QuestionContent[] questions) =>
        new(Guid.NewGuid(), title, "AAAA2B", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, questions);

    private static QuestionContent Open(string prompt, string answer, int points = 1) =>
        new(Guid.NewGuid(), prompt, QuestionType.OpenText, answer, [], points);

    private static QuestionContent Single(
        string prompt,
        string correct,
        string wrong1,
        string wrong2,
        string? wrong3 = null,
        int points = 1)
    {
        var choices = new List<ChoiceContent>
        {
            new(Guid.NewGuid(), correct, true),
            new(Guid.NewGuid(), wrong1, false),
            new(Guid.NewGuid(), wrong2, false)
        };
        if (wrong3 is not null)
        {
            choices.Add(new ChoiceContent(Guid.NewGuid(), wrong3, false));
        }

        return new QuestionContent(
            Guid.NewGuid(),
            prompt,
            QuestionType.SingleChoice,
            string.Empty,
            choices,
            points);
    }

    private static QuestionContent Multi(string prompt, params (string Text, bool Correct)[] choices) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.MultipleChoice,
            string.Empty,
            choices.Select(choice => new ChoiceContent(Guid.NewGuid(), choice.Text, choice.Correct)).ToList());

    private static string AdditionalJson(int points) =>
        $$"""{"questions":[{"prompt":"What is 3/6 as a decimal?","type":"open-text","acceptedAnswer":"0.5","points":{{points}}}]}""";

    private static string VariantJson() =>
        """
        {
          "title": "Дроби — вариант",
          "questions": [
            {
              "prompt": "Чему равно 3+3?",
              "type": "open-text",
              "acceptedAnswer": "6"
            },
            {
              "prompt": "Какое равно одной трети?",
              "type": "single-choice",
              "choices": [
                { "text": "3/6", "isCorrect": true },
                { "text": "1/4", "isCorrect": false },
                { "text": "2/5", "isCorrect": false },
                { "text": "3/5", "isCorrect": false }
              ]
            }
          ]
        }
        """;
}
