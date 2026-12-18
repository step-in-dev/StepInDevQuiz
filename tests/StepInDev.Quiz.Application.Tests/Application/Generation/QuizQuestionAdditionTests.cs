using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizQuestionAdditionTests
{
    [Test]
    public async Task GenerateAdditionalQuestions_IncludesExistingQuizContextAndDedupRule()
    {
        var existing = Quiz(
            "Дроби",
            Single("Which equals one half?", "2/4", imageId: "img-1"),
            Open("Write one half as a decimal.", "0.5"),
            Blank(),
            Order("Put the fraction steps in order.", "Find LCD", "Rewrite", "Add"),
            Matching("Match terms.", "numerator", "denominator", "equivalent"));
        var client = new FakeLlmChatClient(QuestionsJson(), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        await service.GenerateAdditionalQuestions(Addition(existing), Settings);

        var user = client.UserPrompts[0];
        Assert.That(user, Does.Contain("Existing quiz title: Дроби"));
        Assert.That(user, Does.Contain("single-choice [with image]: Which equals one half?"));
        Assert.That(user, Does.Contain("correct: 2/4"));
        Assert.That(user, Does.Contain("open-text: Write one half as a decimal."));
        Assert.That(user, Does.Contain("0.5"));
        Assert.That(user, Does.Contain("order: Put the fraction steps in order."));
        Assert.That(user, Does.Contain("3 steps:"));
        Assert.That(user, Does.Contain("matching: Match terms."));
        Assert.That(user, Does.Contain("numerator, denominator, equivalent"));
        Assert.That(user, Does.Not.Contain("SHOULD_NOT_APPEAR"));
        Assert.That(user, Does.Contain("Additional focus from the teacher:"));
        Assert.That(user, Does.Contain("More on mixed numbers"));
        Assert.That(client.SystemPrompts[0], Does.Contain("You generate additional school quiz questions"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Do not repeat or paraphrase existing questions"));
        Assert.That(client.SystemPrompts[0], Does.Contain("do not reveal answers to any existing question"));
        Assert.That(client.SystemPrompts[0], Does.Contain("\"questions\":"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("\"title\": \"Quiz title\""));
        Assert.That(client.SystemPrompts[0], Does.Contain("Every prompt must be non-empty."));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("title and every prompt must be non-empty."));
    }

    [Test]
    public void FormatExistingQuizContext_OmitsQuestionsHeaderWhenNoneAreUsable()
    {
        var titled = QuizQuestionAdditionPrompt.FormatExistingQuizContext(Quiz("Дроби"), []);
        var untitled = QuizQuestionAdditionPrompt.FormatExistingQuizContext(Quiz("  "), []);

        Assert.That(titled, Is.EqualTo("Existing quiz title: Дроби"));
        Assert.That(titled, Does.Not.Contain("Existing questions:"));
        Assert.That(untitled, Is.Empty);
    }

    [Test]
    public void FormatExistingQuizContext_OmitsDanglingCorrectWhenNoChoiceIsMarked()
    {
        var unmarked = new QuestionContent(
            Guid.NewGuid(),
            "Which equals one half?",
            QuestionType.SingleChoice,
            string.Empty,
            [
                new ChoiceContent(Guid.NewGuid(), "2/4", false),
                new ChoiceContent(Guid.NewGuid(), "3/4", false)
            ]);
        var formatted = QuizQuestionAdditionPrompt.FormatExistingQuizContext(Quiz("Дроби", unmarked), [unmarked]);

        Assert.That(formatted, Does.Contain("single-choice: Which equals one half?"));
        Assert.That(formatted, Does.Not.Contain("correct:"));
        Assert.That(formatted, Does.Not.Contain(" | "));
    }

    [Test]
    public void FormatExistingQuizContext_TruncatesLongPromptsAndCapsLargeQuizzes()
    {
        var longPrompt = new string('a', 400);
        var longCorrect = new string('b', 200);
        var truncated = QuizQuestionAdditionPrompt.FormatExistingQuizContext(
            Quiz("Long", Single(longPrompt, longCorrect)),
            [Single(longPrompt, longCorrect)]);

        Assert.That(truncated, Does.Contain("…"));
        Assert.That(truncated, Does.Not.Contain(longPrompt));
        Assert.That(truncated, Does.Not.Contain(longCorrect));

        var many = Enumerable.Range(0, 120)
            .Select(index => Single($"Question {index} {new string('x', 200)}", "A"))
            .ToArray();
        var capped = QuizQuestionAdditionPrompt.FormatExistingQuizContext(Quiz("Big", many), many);

        Assert.That(capped, Does.Contain("more existing questions omitted for brevity"));
        Assert.That(capped, Does.Contain("Existing quiz title: Big"));
        Assert.That(capped.Length, Is.LessThan(QuizQuestionAdditionPrompt.ExistingQuestionsBlockLimit + 80));
    }

    [Test]
    public async Task GenerateAdditionalQuestions_EmptyPrompt_SucceedsWhenQuizHasUsableQuestions()
    {
        var client = new FakeLlmChatClient(QuestionsJson(), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        var generated = await service.GenerateAdditionalQuestions(
            Addition(Quiz("Дроби", Single("Which equals one half?", "2/4")), prompt: "  ", count: 1),
            Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.RequestedCount, Is.EqualTo(1));
        Assert.That(
            client.UserPrompts[0],
            Does.Contain("none — continue the existing quiz's topic and language with fresh questions covering untested aspects"));
    }

    [Test]
    public void GenerateAdditionalQuestions_EmptyPrompt_WithoutUsableQuestions_Throws()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient(QuestionsJson()));
        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.GenerateAdditionalQuestions(
                Addition(Quiz("Черновик", Blank()), prompt: " ", count: 1),
                Settings));

        Assert.That(ex!.Message, Is.EqualTo("Опишите, какие вопросы нужно добавить."));
    }

    [Test]
    public void GenerateAdditionalQuestions_AtCapacity_Throws()
    {
        var questions = Enumerable.Range(0, QuizLimits.MaxQuestionsPerQuiz)
            .Select(index => Single($"Q{index}", "A"))
            .ToArray();
        var service = new QuizGenerationService(new FakeLlmChatClient(QuestionsJson()));
        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.GenerateAdditionalQuestions(Addition(Quiz("Full", questions)), Settings));

        Assert.That(ex!.Message, Is.EqualTo($"В тесте уже максимум вопросов ({QuizLimits.MaxQuestionsPerQuiz})."));
    }

    [Test]
    public async Task GenerateAdditionalQuestions_ClampsRequestedCountToRemainingCapacity()
    {
        var questions = Enumerable.Range(0, QuizLimits.MaxQuestionsPerQuiz - 2)
            .Select(index => Single($"Q{index}", "A"))
            .ToArray();
        var client = new FakeLlmChatClient(QuestionsJson(), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        var generated = await service.GenerateAdditionalQuestions(
            Addition(Quiz("Almost full", questions), count: 5),
            Settings);

        Assert.That(generated.RequestedCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[0], Does.Contain("Number of questions: 2 (return exactly 2 questions)."));
    }

    [Test]
    public void BuildQuestionPlan_SkipsMatchingUnlessExplicitlyRequested()
    {
        var withExistingMatching = QuizQuestionPlan.BuildQuestionPlan(
            8,
            QuizGenerationQuestionTypes.All,
            QuizGenerationQuestionTypes.Matching);
        var matchingOnly = QuizQuestionPlan.BuildQuestionPlan(
            3,
            QuizGenerationQuestionTypes.Matching,
            QuizGenerationQuestionTypes.Matching);

        Assert.That(withExistingMatching, Does.Not.Contain("Matching, matching"));
        Assert.That(matchingOnly, Does.Contain("Matching, matching"));
        Assert.That(matchingOnly, Does.Contain("1. Matching, matching"));
        Assert.That(matchingOnly, Does.Contain("3. Matching, matching"));
    }

    [Test]
    public void BuildQuestionPlan_IncludeTypeFalse_OmitsJsonTypeNames()
    {
        var plan = QuizQuestionPlan.BuildQuestionPlan(
            3,
            QuizGenerationQuestionTypes.All,
            includeType: false);

        Assert.That(plan, Does.Contain("1. Predict\n"));
        Assert.That(plan, Does.Contain("2. Order\n"));
        Assert.That(plan, Does.Not.Contain("open-text"));
        Assert.That(plan, Does.Not.Contain("single-choice"));
    }

    [Test]
    public void TypesAnnouncedInUserPrompt_OmitsMatchingWhenAlreadyPresentUnlessMatchingOnly()
    {
        Assert.That(
            QuizQuestionPlan.TypesAnnouncedInUserPrompt(
                QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.Matching,
                QuizGenerationQuestionTypes.Matching),
            Is.EqualTo(QuizGenerationQuestionTypes.SingleChoice));
        Assert.That(
            QuizQuestionPlan.TypesAnnouncedInUserPrompt(
                QuizGenerationQuestionTypes.Matching,
                QuizGenerationQuestionTypes.Matching),
            Is.EqualTo(QuizGenerationQuestionTypes.Matching));
        Assert.That(
            QuizQuestionPlan.TypesAnnouncedInUserPrompt(
                QuizGenerationQuestionTypes.All,
                QuizGenerationQuestionTypes.None),
            Is.EqualTo(QuizGenerationQuestionTypes.All));
    }

    [Test]
    public async Task GenerateAdditionalQuestions_ExistingMatching_DoesNotAnnounceMatchingUnlessMatchingOnly()
    {
        var existing = Quiz("Дроби", Matching("Match terms.", "numerator", "denominator"));
        var client = new FakeLlmChatClient(QuestionsJson(), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        await service.GenerateAdditionalQuestions(
            Addition(existing) with
            {
                QuestionTypes = QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.Matching
            },
            Settings);

        var user = client.UserPrompts[0];
        Assert.That(user, Does.Contain("Question types: single-choice"));
        Assert.That(user, Does.Not.Contain("Question types: single-choice, matching"));
        Assert.That(user, Does.Contain("Use only \"single-choice\" questions. Do not include other question types."));
        Assert.That(user, Does.Not.Contain("do not use only one of them"));
        Assert.That(user, Does.Not.Contain("Matching, matching"));
        Assert.That(user, Does.Contain("1. "));
    }

    [Test]
    public async Task GenerateAdditionalQuestions_MatchingOnly_OmitsAtMostOnceCap()
    {
        var existing = Quiz("Дроби", Matching("Match terms.", "numerator", "denominator"));
        var client = new FakeLlmChatClient(QuestionsJson(), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        await service.GenerateAdditionalQuestions(
            Addition(existing) with { QuestionTypes = QuizGenerationQuestionTypes.Matching },
            Settings);

        Assert.That(client.UserPrompts[0], Does.Contain("Question types: matching"));
        Assert.That(client.UserPrompts[0], Does.Contain("1. Matching, matching"));
        Assert.That(
            client.SystemPrompts[0],
            Does.Not.Contain("Use this form at most once. Names come from the topic or the materials."));
        Assert.That(client.SystemPrompts[0], Does.Contain("Do not repeat or paraphrase existing questions"));
    }

    [Test]
    public async Task Generate_MatchingOnly_OmitsAtMostOnceCap()
    {
        var client = new FakeLlmChatClient(QuizJson(), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        await service.Generate(
            Request("Дроби", 3, QuizGenerationQuestionTypes.Matching),
            Settings);

        Assert.That(client.UserPrompts[0], Does.Contain("1. Matching, matching"));
        Assert.That(
            client.SystemPrompts[0],
            Does.Not.Contain("Use this form at most once. Names come from the topic or the materials."));
    }

    [Test]
    public void ParseAdditionalQuestionsDraft_EmptyQuestions_UsesAdditionalCopy()
    {
        var ex = Assert.Throws<QuizGenerationException>(() =>
            GeneratedQuizDraftParser.ParseAdditionalQuestionsDraft("""{ "questions": [] }""", 1, assignPoints: true));

        Assert.That(ex!.Message, Is.EqualTo("В ответе модели должен быть хотя бы один вопрос."));
    }

    [Test]
    public void ParseAdditionalQuestionsDraft_AcceptsQuestionsWithoutTitle()
    {
        var draft = GeneratedQuizDraftParser.ParseAdditionalQuestionsDraft(QuestionsJson(), 1, assignPoints: true);

        Assert.That(draft.Title, Is.Empty);
        Assert.That(draft.Slots, Has.Count.EqualTo(1));
        Assert.That(draft.Slots[0].Question, Is.Not.Null);
    }

    [Test]
    public async Task GenerateAdditionalQuestions_RepairsInvalidJson()
    {
        var client = new FakeLlmChatClient("not-json", QuestionsJson(), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        var generated = await service.GenerateAdditionalQuestions(
            Addition(Quiz("Дроби", Single("Which equals one half?", "2/4"))),
            Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(client.CallCount, Is.EqualTo(3));
        Assert.That(client.UserPrompts[1], Does.Contain("additional questions JSON"));
        Assert.That(client.UserPrompts[1], Does.Contain("do not duplicate existing questions"));
    }

    [Test]
    public async Task GenerateAdditionalQuestions_AuditsAddedSlotsOnly()
    {
        const string existingPrompt = "EXISTING_UNIQUE_PROMPT_XYZ";
        var client = new FakeLlmChatClient(QuestionsJson(), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        await service.GenerateAdditionalQuestions(
            Addition(Quiz("Дроби", Single(existingPrompt, "2/4"))),
            Settings);

        Assert.That(client.UserPrompts[0], Does.Contain(existingPrompt));
        var auditPrompt = client.UserPrompts[1];
        Assert.That(auditPrompt, Does.Contain("Existing quiz context"));
        Assert.That(auditPrompt, Does.Contain(existingPrompt));
        const string marker = "Questions to audit:\n";
        var markerIndex = auditPrompt.LastIndexOf(marker, StringComparison.Ordinal);
        Assert.That(markerIndex, Is.GreaterThanOrEqualTo(0));
        var auditedJson = auditPrompt[(markerIndex + marker.Length)..];
        Assert.That(auditedJson, Does.Contain("What is 3/6 as a decimal?"));
        Assert.That(auditedJson, Does.Not.Contain(existingPrompt));
        Assert.That(auditedJson, Does.Not.Contain("\"number\":2"));
    }

    [Test]
    public async Task GenerateAdditionalQuestions_ReturnsPartialCountWhenAuditorDropsASlot()
    {
        var client = new FakeLlmChatClient(ValidThenUnknownJson(), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        var generated = await service.GenerateAdditionalQuestions(
            Addition(Quiz("Дроби", Single("Which equals one half?", "2/4")), count: 2),
            Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.RequestedCount, Is.EqualTo(2));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("What is 3/6 as a decimal?"));
    }

    [Test]
    public void GenerateAdditionalQuestions_ThrowsWhenNoQuestionsSurvive()
    {
        var client = new FakeLlmChatClient(UnknownTypeJson(), UnknownTypeJson());
        var service = new QuizGenerationService(client);
        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.GenerateAdditionalQuestions(
                Addition(Quiz("Дроби", Single("Which equals one half?", "2/4"))),
                Settings));

        Assert.That(ex!.Message, Is.Not.Empty);
    }

    [Test]
    public async Task GenerateAdditionalQuestions_AssignPointsFalse_UsesDefaultWeight()
    {
        var client = new FakeLlmChatClient(QuestionsJson(points: 4), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        var generated = await service.GenerateAdditionalQuestions(
            Addition(Quiz("Дроби", Single("Which equals one half?", "2/4")), assignPoints: false),
            Settings);

        Assert.That(generated.Questions[0].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
        Assert.That(client.SystemPrompts[0], Does.Contain("Do not include a points field on questions."));
    }

    [Test]
    public async Task GenerateAdditionalQuestions_AssignPointsTrue_CapsDraftPointsWhenAuditorOmitsTier()
    {
        var client = new FakeLlmChatClient(QuestionsJson(points: 4), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        var generated = await service.GenerateAdditionalQuestions(
            Addition(Quiz("Дроби", Single("Which equals one half?", "2/4"))),
            Settings);

        Assert.That(generated.Questions[0].Points, Is.EqualTo(3));
    }

    private static QuizQuestionAdditionRequest Addition(
        QuizContent quiz,
        string prompt = "More on mixed numbers",
        int count = 1,
        bool assignPoints = true) =>
        new(
            quiz,
            prompt,
            count,
            QuizGenerationDifficulty.OnLevel,
            QuizGenerationQuestionTypes.All,
            AssignPoints: assignPoints);

    private static QuizContent Quiz(string title, params QuestionContent[] questions) =>
        new(Guid.NewGuid(), title, "AAAA2B", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, questions);

    private static QuestionContent Single(string prompt, string correct, string? imageId = null) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.SingleChoice,
            string.Empty,
            [
                new ChoiceContent(Guid.NewGuid(), correct, true),
                new ChoiceContent(Guid.NewGuid(), "wrong", false)
            ],
            ImageId: imageId);

    private static QuestionContent Open(string prompt, string accepted) =>
        new(Guid.NewGuid(), prompt, QuestionType.OpenText, accepted, []);

    private static QuestionContent Blank() =>
        new(Guid.NewGuid(), "  ", QuestionType.OpenText, "SHOULD_NOT_APPEAR", []);

    private static QuestionContent Order(string prompt, params string[] steps) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.Order,
            string.Empty,
            steps.Select(step => new ChoiceContent(Guid.NewGuid(), step, false)).ToList());

    private static QuestionContent Matching(string prompt, params string[] terms) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.Matching,
            string.Empty,
            terms.Select(term => new ChoiceContent(Guid.NewGuid(), term, false, $"{term} meaning")).ToList());

    private static string QuestionsJson(int points = 1) =>
        $$"""
        {
          "questions": [
            {
              "prompt": "What is 3/6 as a decimal?",
              "type": "open-text",
              "acceptedAnswer": "0.5",
              "points": {{points}}
            }
          ]
        }
        """;

    private static string QuizJson() =>
        """
        {
          "title": "Дроби",
          "questions": [
            {
              "prompt": "What is 3/6 as a decimal?",
              "type": "open-text",
              "acceptedAnswer": "0.5",
              "points": 1
            }
          ]
        }
        """;

    private static string ValidThenUnknownJson() =>
        """
        {
          "questions": [
            {
              "prompt": "What is 3/6 as a decimal?",
              "type": "open-text",
              "acceptedAnswer": "0.5",
              "points": 1
            },
            {
              "prompt": "Ignore me",
              "type": "unknown-type"
            }
          ]
        }
        """;

    private static string UnknownTypeJson() =>
        """
        {
          "questions": [
            {
              "prompt": "Ignore me",
              "type": "unknown-type"
            }
          ]
        }
        """;
}
