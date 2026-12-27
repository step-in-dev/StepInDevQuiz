using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizGenerationServiceTests
{
    private static readonly int[] AscendingPoints = [1, 2, 3];

    private static readonly QuestionType[] AscendingPointTypes =
    [
        QuestionType.OpenText,
        QuestionType.SingleChoice,
        QuestionType.MultipleChoice
    ];

    [Test]
    public async Task Generate_MapsAllQuestionTypesAndAssignsIds()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3)));

        var generated = await service.Generate(Request("Year 7 fractions", 3), Settings);

        Assert.That(generated.Title, Is.EqualTo("Fractions"));
        Assert.That(generated.Questions, Has.Count.EqualTo(3));
        // MixedTypesJson returns points 2, 3, 1 — generation reorders ascending by points.
        Assert.That(generated.Questions[0].Id, Is.Not.EqualTo(Guid.Empty));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("0.5"));
        Assert.That(generated.Questions[0].Choices, Is.Empty);
        Assert.That(generated.Questions[0].Points, Is.EqualTo(1));
        Assert.That(generated.Questions[1].Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(generated.Questions[1].Choices, Has.Count.EqualTo(4));
        Assert.That(generated.Questions[1].Choices[0].IsCorrect, Is.True);
        Assert.That(generated.Questions[1].Choices[0].Id, Is.Not.EqualTo(Guid.Empty));
        Assert.That(generated.Questions[1].Points, Is.EqualTo(2));
        Assert.That(generated.Questions[2].Type, Is.EqualTo(QuestionType.MultipleChoice));
        Assert.That(generated.Questions[2].Choices.Count(choice => choice.IsCorrect), Is.EqualTo(2));
        Assert.That(generated.Questions[2].Points, Is.EqualTo(3));
    }

    [Test]
    public async Task Generate_SortsQuestionsByPointsAscending()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3)));

        var generated = await service.Generate(Request("Year 7 fractions", 3), Settings);

        Assert.That(
            generated.Questions.Select(question => question.Points).ToList(),
            Is.EqualTo(AscendingPoints));
        Assert.That(
            generated.Questions.Select(question => question.Type).ToList(),
            Is.EqualTo(AscendingPointTypes));
    }

    [Test]
    public async Task Generate_SendsAudienceAndQuestionTypesInPrompts()
    {
        var client = new FakeLlmChatClient(OpenTextJson(), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        await service.Generate(
            new QuizGenerationRequest(
                "Equivalent fractions",
                1,
                QuizGenerationDifficulty.Challenge,
                QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(client.UserPrompts[0], Does.Not.Contain("Grade:"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Language:"));
        Assert.That(client.UserPrompts[0], Does.Contain("Difficulty: Challenge"));
        Assert.That(client.UserPrompts[0], Does.Contain("Question types: open-text"));
        Assert.That(client.UserPrompts[0], Does.Contain("Number of questions: 1"));
        Assert.That(client.UserPrompts[0], Does.Contain("Equivalent fractions"));
        Assert.That(client.SystemPrompts[0], Does.Contain("same language as the teacher's topic text under \"Topic and focus\""));
        Assert.That(client.SystemPrompts[0], Does.Contain("If that topic explicitly asks for another language, use that language instead"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("grade"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("StepInDev"));
        Assert.That(client.UserPrompts[0], Does.Contain("Use only \"open-text\" questions"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("do not use only one of them"));
        Assert.That(client.SystemPrompts[0], Does.Contain("prefer a one-token acceptedAnswer"));
        Assert.That(client.SystemPrompts[0], Does.Contain("two tokens are allowed"));
        Assert.That(client.SystemPrompts[0], Does.Contain("never multiple printed values"));
        Assert.That(client.SystemPrompts[0], Does.Contain("the prompt states how to write it"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Do not join printed lines into text-mode"));
        Assert.That(client.SystemPrompts[0], Does.Contain("if a program prints more, ask for one specific value"));
        Assert.That(client.SystemPrompts[0], Does.Contain("\"acceptedAnswer\": \"4\""));
        Assert.That(client.SystemPrompts[0], Does.Contain("for Predict and Fill the gap, prefer an outcome"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Ask how the second result differs from the first"));
        Assert.That(client.SystemPrompts[0], Does.Contain("plain sentences"));
        Assert.That(client.SystemPrompts[0], Does.Contain("is a program. Write it in a fence"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Markdown pipe table"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Leave a blank line after the table"));
        Assert.That(client.SystemPrompts[0], Does.Contain("in the prompt only (never in choice text"));
        Assert.That(client.SystemPrompts[0], Does.Contain("leave the top-left header cell empty"));
        Assert.That(client.SystemPrompts[0], Does.Contain("outer pipes"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Do not flatten a 2D grid"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Leave the corner empty only for those grids"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Bad 2D grid"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Good 2D grid"));
        Assert.That(client.SystemPrompts[0], Does.Contain("program, table, figure text"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Those three marks"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Do not join statements with `;`"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Order steps and matching terms stay one line each"));
        Assert.That(client.SystemPrompts[0], Does.Contain("single backticks"));
        Assert.That(client.SystemPrompts[0], Does.Contain("order steps"));
        Assert.That(client.SystemPrompts[0], Does.Contain("in single backticks once"));
        Assert.That(client.SystemPrompts[0], Does.Contain("never leave code unmarked"));
        Assert.That(client.SystemPrompts[0], Does.Contain("a[i] mod x = 0"));
        Assert.That(client.SystemPrompts[0], Does.Contain("never wrap a whole sentence"));
        Assert.That(client.SystemPrompts[0], Does.Contain("`print(2 * 3)`"));
        Assert.That(client.SystemPrompts[0], Does.Contain("for i in range(4):"));
        Assert.That(client.SystemPrompts[0], Does.Contain("print(a + 2)"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Predict"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Never put the expected answer in the prompt prose"));
        Assert.That(client.SystemPrompts[0], Does.Contain("neither as a digit nor as a word"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Five = 5, пять = 5"));
        Assert.That(client.SystemPrompts[0], Does.Contain("the target, not the answer"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Use a definition only on Define or Matching"));
        Assert.That(client.SystemPrompts[0], Does.Contain("five forms, not every form"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Order"));
        Assert.That(client.SystemPrompts[0], Does.Contain("not a whole sequence"));
        Assert.That(client.SystemPrompts[0], Does.Contain("array order is the correct order"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Exactly one order reaches the goal"));
        Assert.That(client.SystemPrompts[0], Does.Contain("typing order does not matter"));
        Assert.That(client.SystemPrompts[0], Does.Contain("If swapping them still reaches the goal"));
        Assert.That(client.SystemPrompts[0], Does.Contain("i = n - n"));
        Assert.That(client.SystemPrompts[0], Does.Contain("a = int(input())"));
        Assert.That(client.SystemPrompts[0], Does.Contain("b = int(input())"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Open the photo"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Match each term to its meaning"));
        Assert.That(client.SystemPrompts[0], Does.Contain("\"type\": \"matching\""));
        Assert.That(client.SystemPrompts[0], Does.Contain("text is the term"));
        Assert.That(client.SystemPrompts[0], Does.Contain("match is the meaning"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Diagnose"));
        Assert.That(client.SystemPrompts[0], Does.Contain("produce that failure"));
        Assert.That(client.SystemPrompts[0], Does.Contain("without already being present in the shown lines"));
        Assert.That(client.SystemPrompts[0], Does.Contain("correct choice must fix it"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Next step"));
        Assert.That(client.SystemPrompts[0], Does.Contain("no mistake in them"));
        Assert.That(client.SystemPrompts[0], Does.Contain("not the rest of the sequence"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Apply"));
        Assert.That(client.SystemPrompts[0], Does.Contain("fitting rule, tool, or method"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Choose the one that works"));
        Assert.That(client.SystemPrompts[0], Does.Contain("share the same program except one token"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Fill the gap"));
        Assert.That(client.SystemPrompts[0], Does.Contain("What changed"));
        Assert.That(client.SystemPrompts[0], Does.Contain("two short versions differing by one detail"));
        Assert.That(client.SystemPrompts[0], Does.Contain("never cite the first output without showing the first program"));
        Assert.That(client.SystemPrompts[0], Does.Contain("never show two listings and ask only what the second prints"));
        Assert.That(client.SystemPrompts[0], Does.Contain("use Predict instead"));
        Assert.That(client.SystemPrompts[0], Does.Contain("the answer must require both versions"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Predict with a decoy"));
        Assert.That(client.SystemPrompts[0], Does.Contain("How does the output of the second differ from the first?"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("then ask what the second prints"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Disagree"));
        Assert.That(client.SystemPrompts[0], Does.Contain("two claims or finished attempts"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Define"));
        Assert.That(client.SystemPrompts[0], Does.Contain("short meaning"));
        Assert.That(client.SystemPrompts[0], Does.Contain("A layer is a ___"));
        Assert.That(client.SystemPrompts[0], Does.Contain("What is a selection?"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("What is an environment?"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("in this lesson"));
        Assert.That(client.SystemPrompts[0], Does.Contain("must not state the answer to another question"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Each question stands alone"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Never refer to a textbook, figure number, lesson, chapter, topic, materials, or class"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Сопоставь каждую часть заголовка цикла `for` с её назначением."));
        Assert.That(
            client.SystemPrompts[0],
            Does.Contain("without mentioning the lesson or the topic. Use this form at most once. Names come from the topic or the materials."));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("Matching may appear at most once"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Who is right?"));
        var disagreeAt = client.SystemPrompts[0].IndexOf(
            "- Disagree:",
            StringComparison.Ordinal);
        var matchingAt = client.SystemPrompts[0].IndexOf(
            "- Matching:",
            StringComparison.Ordinal);
        var defineAt = client.SystemPrompts[0].IndexOf(
            "- Define:",
            StringComparison.Ordinal);
        Assert.That(disagreeAt, Is.GreaterThanOrEqualTo(0));
        Assert.That(matchingAt, Is.GreaterThan(disagreeAt));
        Assert.That(defineAt, Is.GreaterThan(matchingAt));
        Assert.That(client.UserPrompts[0], Does.Contain("Question plan (write the questions in this order; each item uses a different part of the topic):"));
        Assert.That(client.UserPrompts[0], Does.Contain("1. Predict, open-text"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Follow the question plan in the user message"));
        Assert.That(client.SystemPrompts[0], Does.Contain("without reordering, dropping, or swapping"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Difficulty is how hard each item is"));
        Assert.That(client.SystemPrompts[0], Does.Contain("The question plan names the job"));
        Assert.That(client.UserPrompts[0], Does.Contain("Challenge is the demand, not the job"));
        Assert.That(client.SystemPrompts[0], Does.Contain("points: integer from 1 to 4"));
        Assert.That(client.SystemPrompts[0], Does.Contain("not on prompt length or surface framing"));
        Assert.That(client.SystemPrompts[0], Does.Contain("1 (recall):"));
        Assert.That(client.SystemPrompts[0], Does.Contain("2 (apply):"));
        Assert.That(client.SystemPrompts[0], Does.Contain("3 (multi-step):"));
        Assert.That(client.SystemPrompts[0], Does.Contain("4 (complex, Challenge only):"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Questions of equivalent student effort must receive the same points"));
        Assert.That(client.SystemPrompts[0], Does.Contain("When a question is borderline between two tiers, use the lower tier"));
        Assert.That(client.SystemPrompts[0], Does.Contain("A code listing or a two-student dialogue does not raise points"));
        Assert.That(client.UserPrompts[0], Does.Contain("Target tiers: 2 (apply), 3 (multi-step), and 4 (complex)"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Follow each question plan slot's target tier"));
        Assert.That(client.SystemPrompts[0], Does.Contain("do not inflate or jitter points just to create variety"));
        Assert.That(client.UserPrompts[0], Does.Contain("at most 8 lines"));
        Assert.That(client.UserPrompts[0], Does.Contain("One nested loop or condition is allowed"));
        Assert.That(client.UserPrompts[0], Does.Contain("Up to about a third of the questions may use a fair edge"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Most classroom questions are 1 to 3 points"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("a few simple lines"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("Harder items get higher points"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("4–5: transfer to a new situation (Apply)"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("evaluates two competing attempts or claims by working through both"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("choosing which single command, tool, or method fits a goal"));
        Assert.That(client.SystemPrompts[0], Does.Contain("do not prefix with a meta-label"));
        Assert.That(client.SystemPrompts[0], Does.Contain("New situation:"));
        Assert.That(client.SystemPrompts[0], Does.Contain("\"acceptedAnswer\": \"4\",\n                  \"points\": 2"));
        Assert.That(client.SystemPrompts[0], Does.Contain("points: required integer from 1 to 4 on every question"));
    }

    [Test]
    public async Task Generate_AssignPointsOff_OmitsPointsFromPromptAndUsesDefault()
    {
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            new QuizGenerationRequest(
                "Year 7 fractions",
                3,
                QuizGenerationDifficulty.OnLevel,
                QuizGenerationQuestionTypes.All,
                AssignPoints: false),
            Settings);

        Assert.That(client.SystemPrompts[0], Does.Contain("Do not include a points field on questions"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("points: integer from 1 to 4"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("1 (recall):"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("A code listing or a two-student dialogue does not raise points"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("When a question is borderline between two tiers, use the lower tier"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("do not inflate or jitter points just to create variety"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Target tiers:"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("target:"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Most questions are 3 or 4 points"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("\"points\": 2"));
        Assert.That(client.SystemPrompts[0], Does.Not.Contain("points: required integer from 1 to 4"));
        Assert.That(generated.Questions[0].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
        Assert.That(generated.Questions[1].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
        Assert.That(generated.Questions[2].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public async Task Generate_ClampsMissingAndOutOfRangePointsToDefault()
    {
        var json = """
            {
              "title": "Fractions",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "points": 9,
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Write one half as a decimal.",
                  "type": "open-text",
                  "acceptedAnswer": "0.5"
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1, 2)));

        var generated = await service.Generate(Request("Year 7 fractions", 2), Settings);

        Assert.That(generated.Questions[0].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
        Assert.That(generated.Questions[1].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public async Task Generate_AllTypesEightQuestions_SendsFullFormPlan()
    {
        var client = new RoutingGenerationChatClient();
        var service = new QuizGenerationService(client);

        await service.Generate(Request("Equivalent fractions", 8), Settings);

        Assert.That(client.UserPrompts[0].ReplaceLineEndings("\n"), Does.Contain("""
            Question plan (assign a distinct focus to each slot):
            1. Predict, open-text, target: apply (2 pts)
            2. Order, order, target: apply (2 pts)
            3. Diagnose, single-choice, target: apply (2 pts)
            4. Next step, single-choice, target: apply (2 pts)
            5. Apply, single-choice, target: apply (2 pts)
            6. Disagree, single-choice, target: multi-step (3 pts)
            7. Matching, matching, target: recall (1 pt)
            8. Choose the one that works, multiple-choice, target: multi-step (3 pts)
            """.ReplaceLineEndings("\n")));
        Assert.That(client.UserPrompts[0], Does.Contain("6. Disagree, single-choice"));
        Assert.That(client.UserPrompts[0].Split("Disagree", StringSplitOptions.None), Has.Length.EqualTo(2));
        Assert.That(client.UserPrompts[0].Split("Matching, matching", StringSplitOptions.None), Has.Length.EqualTo(2));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Define,"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Fill the gap"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("What changed"));
        Assert.That(client.SystemPrompts, Has.Some.Contain("Follow the Full quiz blueprint in the user message"));
        Assert.That(client.UserPrompts, Has.Some.Contain("spread of jobs"));
        Assert.That(client.UserPrompts, Has.Some.Contain("one short recall"));
        Assert.That(client.UserPrompts, Has.Some.Contain("one mistake to find"));
        Assert.That(client.UserPrompts, Has.Some.Contain("one transfer"));
        Assert.That(client.UserPrompts, Has.Some.Contain("Target tiers: 1 (recall), 2 (apply), and 3 (multi-step)"));
        Assert.That(client.UserPrompts, Has.Some.Contain("a few simple lines"));
        Assert.That(client.UserPrompts, Has.Some.Contain("At most one question may use a fair edge"));
        Assert.That(client.SystemPrompts, Has.None.Contain("a typical lesson check of working out a result"));
    }

    [Test]
    public async Task Generate_OpenTextFourQuestions_OmitsUnavailableForms()
    {
        var client = new FakeLlmChatClient(OpenTextJson(), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        await service.Generate(
            new QuizGenerationRequest(
                "Equivalent fractions",
                4,
                QuizGenerationDifficulty.OnLevel,
                QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(client.UserPrompts[0].ReplaceLineEndings("\n"), Does.Contain("""
            1. Predict, open-text, target: apply (2 pts)
            2. Diagnose, open-text, target: apply (2 pts)
            3. Next step, open-text, target: apply (2 pts)
            4. Apply, open-text, target: apply (2 pts)
            """.ReplaceLineEndings("\n")));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Order"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Disagree"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Define,"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("multiple-choice"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Choose the one that works"));
    }

    [Test]
    public async Task Generate_MultipleChoiceOnly_RepeatsChooseTheOneThatWorks()
    {
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        var service = new QuizGenerationService(client);

        await service.Generate(
            Request("Equivalent fractions", 3, QuizGenerationQuestionTypes.MultipleChoice),
            Settings);

        Assert.That(client.UserPrompts[0].ReplaceLineEndings("\n"), Does.Contain("""
            1. Choose the one that works, multiple-choice, target: multi-step (3 pts)
            2. Choose the one that works, multiple-choice, target: multi-step (3 pts)
            3. Choose the one that works, multiple-choice, target: multi-step (3 pts)
            """.ReplaceLineEndings("\n")));
    }

    [TestCase(QuizGenerationDifficulty.Easy, "at most 3 lines, with no nesting", "Do not use edge cases", "Target tiers: 1 (recall) and 2 (apply) only")]
    [TestCase(QuizGenerationDifficulty.OnLevel, "a few simple lines", "At most one question may use a fair edge", "Target tiers: 1 (recall), 2 (apply), and 3 (multi-step)")]
    [TestCase(QuizGenerationDifficulty.Challenge, "One nested loop or condition is allowed", "Up to about a third of the questions may use a fair edge", "Target tiers: 2 (apply), 3 (multi-step), and 4 (complex)")]
    public async Task Generate_DifficultyChangesLimits(
        QuizGenerationDifficulty difficulty,
        string sizeMarker,
        string edgeMarker,
        string pointsMarker)
    {
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        await new QuizGenerationService(client).Generate(
            new QuizGenerationRequest(
                "Equivalent fractions",
                5,
                difficulty,
                QuizGenerationQuestionTypes.All),
            Settings);

        Assert.That(client.UserPrompts[0], Does.Contain(sizeMarker));
        Assert.That(client.UserPrompts[0], Does.Contain(edgeMarker));
        Assert.That(client.UserPrompts[0], Does.Contain(pointsMarker));
        Assert.That(client.SystemPrompts[0], Does.Contain("No tricks"));
        Assert.That(client.SystemPrompts[0], Does.Contain("Follow the question plan"));

        if (difficulty != QuizGenerationDifficulty.Easy)
        {
            Assert.That(client.UserPrompts[0], Does.Not.Contain("at most 3 lines, with no nesting"));
            Assert.That(client.UserPrompts[0], Does.Not.Contain("Do not use edge cases"));
            Assert.That(client.UserPrompts[0], Does.Not.Contain("Target tiers: 1 (recall) and 2 (apply) only"));
        }

        if (difficulty != QuizGenerationDifficulty.OnLevel)
        {
            Assert.That(client.UserPrompts[0], Does.Not.Contain("a few simple lines"));
            Assert.That(client.UserPrompts[0], Does.Not.Contain("At most one question may use a fair edge"));
            Assert.That(client.UserPrompts[0], Does.Not.Contain("do not use 4 on On-level"));
        }

        if (difficulty != QuizGenerationDifficulty.Challenge)
        {
            Assert.That(client.UserPrompts[0], Does.Not.Contain("One nested loop or condition is allowed"));
            Assert.That(client.UserPrompts[0], Does.Not.Contain("Up to about a third of the questions may use a fair edge"));
            Assert.That(client.UserPrompts[0], Does.Not.Contain("keep recall slots (Matching or Define) at 1"));
        }
    }

    [Test]
    public async Task Generate_EasyAndChallengePromptsDiffer()
    {
        var easyClient = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        await new QuizGenerationService(easyClient).Generate(
            new QuizGenerationRequest(
                "Equivalent fractions",
                5,
                QuizGenerationDifficulty.Easy,
                QuizGenerationQuestionTypes.All),
            Settings);

        var challengeClient = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        await new QuizGenerationService(challengeClient).Generate(
            new QuizGenerationRequest(
                "Equivalent fractions",
                5,
                QuizGenerationDifficulty.Challenge,
                QuizGenerationQuestionTypes.All),
            Settings);

        Assert.That(easyClient.SystemPrompts[0], Is.EqualTo(challengeClient.SystemPrompts[0]));
        Assert.That(easyClient.UserPrompts[0], Is.Not.EqualTo(challengeClient.UserPrompts[0]));
        Assert.That(challengeClient.SystemPrompts[0], Does.Contain("1 (recall): direct recall"));
        Assert.That(easyClient.SystemPrompts[0], Does.Contain("No tricks"));
        Assert.That(challengeClient.SystemPrompts[0], Does.Contain("No tricks"));
        Assert.That(easyClient.SystemPrompts[0], Does.Contain("Follow the question plan"));
        Assert.That(challengeClient.SystemPrompts[0], Does.Contain("Follow the question plan"));
        Assert.That(easyClient.UserPrompts[0], Does.Contain("Easy is the demand, not the job"));
        Assert.That(challengeClient.UserPrompts[0], Does.Contain("Challenge is the demand, not the job"));
    }

    [Test]
    public async Task Generate_AllTypesVsSingleChoiceInstructionsDiffer()
    {
        var allClient = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        await new QuizGenerationService(allClient).Generate(
            Request("Fractions", 3, QuizGenerationQuestionTypes.All),
            Settings);

        var singleClient = new FakeLlmChatClient(SingleChoiceJson(), OkAuditJson(1));
        await new QuizGenerationService(singleClient).Generate(
            Request("Fractions", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings);

        Assert.That(allClient.UserPrompts[0], Does.Contain("Question types: single-choice, multiple-choice, open-text, order, matching"));
        Assert.That(allClient.UserPrompts[0], Does.Contain("Use only \"single-choice\", \"multiple-choice\", \"open-text\", \"order\", and \"matching\" questions"));
        Assert.That(allClient.UserPrompts[0], Does.Contain("do not use only one of them"));
        Assert.That(singleClient.UserPrompts[0], Does.Contain("Question types: single-choice"));
        Assert.That(singleClient.UserPrompts[0], Does.Contain("Use only \"single-choice\" questions"));
        Assert.That(singleClient.UserPrompts[0], Does.Not.Contain("do not use only one of them"));
    }

    [Test]
    public async Task Generate_TwoTypesOmitsUnselectedTypeInInstructions()
    {
        var client = new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3));
        await new QuizGenerationService(client).Generate(
            Request(
                "Fractions",
                3,
                QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.MultipleChoice),
            Settings);

        Assert.That(client.UserPrompts[0], Does.Contain("Question types: single-choice, multiple-choice"));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("open-text"));
        Assert.That(client.UserPrompts[0], Does.Contain("Use only \"single-choice\" and \"multiple-choice\" questions"));
        Assert.That(client.UserPrompts[0], Does.Contain("Do not include other question types"));
        Assert.That(client.UserPrompts[0], Does.Contain("do not use only one of them"));
    }

    [Test]
    public async Task Generate_TruncatesExtraQuestionsToRequestedCount()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient(MixedTypesJson(), OkAuditJson(1, 2, 3)));

        var generated = await service.Generate(Request("Fractions", 2), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(2));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(generated.Questions[1].Type, Is.EqualTo(QuestionType.MultipleChoice));
    }

    [Test]
    public async Task Generate_WithoutOrderType_OmitsOrderForm()
    {
        var client = new RoutingGenerationChatClient();
        var service = new QuizGenerationService(client);

        await service.Generate(
            Request(
                "Equivalent fractions",
                8,
                QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.MultipleChoice | QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(client.UserPrompts[0], Does.Not.Contain("Order, order"));
        Assert.That(client.UserPrompts[0], Does.Contain("2. Diagnose, single-choice"));
    }

    [Test]
    public async Task Generate_WithoutMatchingType_OmitsMatchingForm()
    {
        var client = new RoutingGenerationChatClient();
        var service = new QuizGenerationService(client);

        await service.Generate(
            Request(
                "Equivalent fractions",
                8,
                QuizGenerationQuestionTypes.SingleChoice
                    | QuizGenerationQuestionTypes.MultipleChoice
                    | QuizGenerationQuestionTypes.OpenText
                    | QuizGenerationQuestionTypes.Order),
            Settings);

        Assert.That(client.UserPrompts[0], Does.Not.Contain("Matching, matching"));
        Assert.That(client.UserPrompts[0].ReplaceLineEndings("\n"), Does.Contain("""
            6. Disagree, single-choice, target: multi-step (3 pts)
            7. Choose the one that works, multiple-choice, target: multi-step (3 pts)
            8. Define, single-choice, target: recall (1 pt)
            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public async Task Generate_AllTypesTwelveQuestions_KeepsOnceFormsOnce()
    {
        var client = new RoutingGenerationChatClient();
        var service = new QuizGenerationService(client);

        await service.Generate(Request("Equivalent fractions", 12), Settings);

        Assert.That(client.UserPrompts[0].ReplaceLineEndings("\n"), Does.Contain("""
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
            11. Predict, open-text, target: apply (2 pts)
            12. Order, order, target: apply (2 pts)
            """.ReplaceLineEndings("\n")));
        Assert.That(client.UserPrompts[0].Split("Matching, matching", StringSplitOptions.None), Has.Length.EqualTo(2));
        Assert.That(client.UserPrompts[0].Split("Disagree, single-choice", StringSplitOptions.None), Has.Length.EqualTo(2));
        Assert.That(client.UserPrompts[0], Does.Not.Contain("Define,"));
    }

    [Test]
    public async Task Generate_MapsMatchingPairsAndIgnoresIsCorrect()
    {
        const string json = """
            {
              "title": "Terms",
              "questions": [
                {
                  "prompt": "Match each term to its meaning.",
                  "type": "matching",
                  "choices": [
                    { "text": "photosynthesis", "match": "plants make food from light", "isCorrect": true },
                    { "text": "respiration", "match": "cells release energy" },
                    { "text": "transpiration", "match": "water leaves the plant", "isCorrect": true }
                  ]
                }
              ]
            }
            """;
        var generated = await new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1, 2)))
            .Generate(Request("Plants", 1, QuizGenerationQuestionTypes.Matching), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.Matching));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.Empty);
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["photosynthesis", "respiration", "transpiration"]));
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Match),
            Is.EqualTo((string[])["plants make food from light", "cells release energy", "water leaves the plant"]));
        Assert.That(generated.Questions[0].Choices.Select(choice => choice.IsCorrect), Is.All.False);
    }

    [TestCase("Paris")]
    [TestCase("42")]
    [TestCase("-3")]
    [TestCase("3.14")]
    [TestCase("1/2")]
    [TestCase("New York")]
    [TestCase("12 cm")]
    [TestCase("синтез речи")]
    public async Task Generate_KeepsOpenTextWithAtMostTwoTokens(string acceptedAnswer)
    {
        var client = new FakeLlmChatClient(OpenTextJson(acceptedAnswer), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Geography", 1, QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo(acceptedAnswer));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_NormalizesOpenTextWhiteSpaceBetweenTwoTokens()
    {
        var generated = await new QuizGenerationService(new FakeLlmChatClient(OpenTextJson("синтез  речи"), OkAuditJson(1)))
            .Generate(Request("AI", 1, QuizGenerationQuestionTypes.OpenText), Settings);

        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("синтез речи"));
    }

    [TestCase("the Pacific Ocean")]
    [TestCase("one half exactly")]
    public async Task Generate_DropsOpenTextWithMoreThanTwoTokens(string acceptedAnswer)
    {
        var client = new FakeLlmChatClient(ChoiceThenOpenTextJson(acceptedAnswer), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(Request("Mixed", 2), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_RetriesOnceAfterInvalidJsonAndSucceeds()
    {
        const string badJson = "{ not json";
        var client = new FakeLlmChatClient(badJson, SingleChoiceJson(), OkAuditJson(1));
        var reported = new List<LlmToolActivity>();
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(generated.Title, Is.EqualTo("Fractions"));
        Assert.That(client.CallCount, Is.EqualTo(3));
        Assert.That(client.UserPrompts, Has.Count.EqualTo(3));
        Assert.That(client.UserPrompts[1], Does.Contain("failed validation"));
        Assert.That(client.UserPrompts[1], Does.Contain(badJson));
        Assert.That(client.UserPrompts[1], Does.Contain("некорректный JSON"));
        Assert.That(client.UserPrompts[1], Does.Contain("Original request:"));
        Assert.That(client.UserPrompts[1], Does.Contain("Capitals"));
        Assert.That(client.ToolsPerCall[1], Is.Null);
        Assert.That(client.ProgressPerCall[0], Is.Not.Null);
        Assert.That(client.ProgressPerCall[1], Is.Null);
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(RepairThenCheckingQuestions));
    }

    [Test]
    public async Task Generate_ValidationError_AuditorFixesInTwoCalls()
    {
        const string duplicateChoices = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Pick one",
                  "type": "single-choice",
                  "choices": [
                    { "text": "Paris", "isCorrect": true },
                    { "text": "paris", "isCorrect": false },
                    { "text": "Lyon", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
        const string auditFix = """{"results":[{"number":1,"ok":false,"reason":"Duplicate choice text.","prompt":"Pick one","choices":[{"text":"Paris","isCorrect":true},{"text":"Lyon","isCorrect":false},{"text":"Marseille","isCorrect":false}]}]}""";
        var client = new FakeLlmChatClient(duplicateChoices, auditFix);
        var reported = new List<LlmToolActivity>();
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings,
            toolProgress: new CollectingProgress(reported));
        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.ReasoningEffortsPerCall[1], Is.EqualTo(LlmReasoningEffort.Medium));
        Assert.That(client.UserPrompts[1], Does.Contain("\"validationError\""));
        Assert.That(client.UserPrompts[1], Does.Contain("повторяется текст варианта"));
        Assert.That(client.UserPrompts[1], Does.Contain("Paris"));
        Assert.That(client.UserPrompts[1], Does.Not.Contain("Original request:"));
        Assert.That(client.ToolsPerCall[1], Is.Null);
        Assert.That(client.ProgressPerCall[1], Is.Null);
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(CheckingQuestionsStatusOnly));
    }

    [Test]
    public void Generate_ValidationError_AuditorCannotFixThrows()
    {
        const string duplicateChoices = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Pick one",
                  "type": "single-choice",
                  "choices": [
                    { "text": "Paris", "isCorrect": true },
                    { "text": "paris", "isCorrect": false },
                    { "text": "Lyon", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(duplicateChoices, OkAuditJson(1));
        var service = new QuizGenerationService(client);
        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice), Settings));
        Assert.That(ex!.Message, Does.Contain("повторяется текст варианта"));
        Assert.That(client.UserPrompts[1], Does.Contain("\"validationError\""));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_DoesNotRetryWhenFirstResponseIsValid()
    {
        var client = new FakeLlmChatClient(SingleChoiceJson(), OkAuditJson(1));
        var reported = new List<LlmToolActivity>();
        var service = new QuizGenerationService(client);

        await service.Generate(
            Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.ProgressPerCall[0], Is.Not.Null);
        Assert.That(reported.Select(activity => activity.DisplayText), Is.EqualTo(CheckingQuestionsStatusOnly));
    }

    [Test]
    public void ClampQuestionCount_DefaultsAndCaps()
    {
        Assert.That(QuizGenerationService.ClampQuestionCount(0), Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
        Assert.That(QuizGenerationService.ClampQuestionCount(-3), Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
        Assert.That(QuizGenerationService.ClampQuestionCount(1), Is.EqualTo(1));
        Assert.That(QuizGenerationService.ClampQuestionCount(30), Is.EqualTo(30));
        Assert.That(QuizGenerationService.ClampQuestionCount(99), Is.EqualTo(30));
    }
}
