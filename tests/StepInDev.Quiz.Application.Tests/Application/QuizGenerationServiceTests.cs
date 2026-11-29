using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizGenerationServiceTests
{
    private static readonly LlmSettings Settings = new("https://api.deepseek.com", "test-key", "deepseek-flash");
    private static readonly string[] RepairStatusOnly = [LlmGenerationStatuses.Repairing];
    private static readonly string[] CheckingOrderStatusOnly = [LlmGenerationStatuses.CheckingOrder];
    private static readonly string[] RepairThenCheckingOrder =
        [LlmGenerationStatuses.Repairing, LlmGenerationStatuses.CheckingOrder];

    [Test]
    public async Task Generate_MapsAllQuestionTypesAndAssignsIds()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient(MixedTypesJson()));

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

    private static readonly int[] AscendingPoints = [1, 2, 3];

    private static readonly QuestionType[] AscendingPointTypes =
    [
        QuestionType.OpenText,
        QuestionType.SingleChoice,
        QuestionType.MultipleChoice
    ];

    [Test]
    public async Task Generate_SortsQuestionsByPointsAscending()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient(MixedTypesJson()));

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
        var client = new FakeLlmChatClient(OpenTextJson());
        var service = new QuizGenerationService(client);

        await service.Generate(
            new QuizGenerationRequest(
                "Equivalent fractions",
                1,
                QuizGenerationDifficulty.Challenge,
                QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(client.LastUserPrompt, Does.Not.Contain("Grade:"));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Language:"));
        Assert.That(client.LastUserPrompt, Does.Contain("Difficulty: Challenge"));
        Assert.That(client.LastUserPrompt, Does.Contain("Question types: open-text"));
        Assert.That(client.LastUserPrompt, Does.Contain("Number of questions: 1"));
        Assert.That(client.LastUserPrompt, Does.Contain("Equivalent fractions"));
        Assert.That(client.LastSystemPrompt, Does.Contain("same language as the teacher's topic text under \"Topic and focus\""));
        Assert.That(client.LastSystemPrompt, Does.Contain("If that topic explicitly asks for another language, use that language instead"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("grade"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("StepInDev"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Use only \"open-text\" questions"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("do not use only one of them"));
        Assert.That(client.LastSystemPrompt, Does.Contain("prefer a one-token acceptedAnswer"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Two tokens are allowed"));
        Assert.That(client.LastSystemPrompt, Does.Contain("not several values from program output"));
        Assert.That(client.LastSystemPrompt, Does.Contain("The prompt says how to write it"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not join printed lines"));
        Assert.That(client.LastSystemPrompt, Does.Contain("do not ask the student to type the whole output"));
        Assert.That(client.LastSystemPrompt, Does.Contain("\"acceptedAnswer\": \"4\""));
        Assert.That(client.LastSystemPrompt, Does.Contain("For Predict and Fill the gap, prefer an outcome"));
        Assert.That(client.LastSystemPrompt, Does.Contain("For What changed, the outcome is the effect of the one change"));
        Assert.That(client.LastSystemPrompt, Does.Contain("plain sentences"));
        Assert.That(client.LastSystemPrompt, Does.Contain("is a program. Write it in a fence"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Markdown pipe table"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Leave a blank line after the table"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Never put a table in choice text"));
        Assert.That(client.LastSystemPrompt, Does.Contain("leave the top-left header cell empty"));
        Assert.That(client.LastSystemPrompt, Does.Contain("outer pipes"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not flatten a 2D grid"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Leave the corner empty only for those grids"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Bad 2D grid"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Good 2D grid"));
        Assert.That(client.LastSystemPrompt, Does.Contain("a program, a table, a figure"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Those three marks"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not join statements with `;`"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Order steps and matching terms stay one line each"));
        Assert.That(client.LastSystemPrompt, Does.Contain("single backticks"));
        Assert.That(client.LastSystemPrompt, Does.Contain("order steps"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Wrap the whole fragment"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not leave those fragments unmarked"));
        Assert.That(client.LastSystemPrompt, Does.Contain("a[i] mod x = 0"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not wrap a whole sentence"));
        Assert.That(client.LastSystemPrompt, Does.Contain("`print(2 * 3)`"));
        Assert.That(client.LastSystemPrompt, Does.Contain("for i in range(4):"));
        Assert.That(client.LastSystemPrompt, Does.Contain("print(a + 2)"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Predict"));
        Assert.That(client.LastSystemPrompt, Does.Contain("does not appear in the prompt's own sentences"));
        Assert.That(client.LastSystemPrompt, Does.Contain("neither as a digit nor as a word"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Five and 5 are the same value"));
        Assert.That(client.LastSystemPrompt, Does.Contain("the target, not the answer"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Use a definition only on the Define slot"));
        Assert.That(client.LastSystemPrompt, Does.Contain("five different forms"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Order"));
        Assert.That(client.LastSystemPrompt, Does.Contain("not a whole sequence"));
        Assert.That(client.LastSystemPrompt, Does.Contain("array order is the correct order"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Exactly one order reaches the goal"));
        Assert.That(client.LastSystemPrompt, Does.Contain("typing order does not matter"));
        Assert.That(client.LastSystemPrompt, Does.Contain("If swapping them still reaches the goal"));
        Assert.That(client.LastSystemPrompt, Does.Contain("linear data-dependency chain"));
        Assert.That(client.LastSystemPrompt, Does.Contain("a = int(input())"));
        Assert.That(client.LastSystemPrompt, Does.Contain("b = int(input())"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Open the photo"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Match each term to its meaning"));
        Assert.That(client.LastSystemPrompt, Does.Contain("\"type\": \"matching\""));
        Assert.That(client.LastSystemPrompt, Does.Contain("text is the term"));
        Assert.That(client.LastSystemPrompt, Does.Contain("match is the meaning"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Diagnose"));
        Assert.That(client.LastSystemPrompt, Does.Contain("produce that failure"));
        Assert.That(client.LastSystemPrompt, Does.Contain("do not already have"));
        Assert.That(client.LastSystemPrompt, Does.Contain("already match the correct choice"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Next step"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Those steps contain no mistake"));
        Assert.That(client.LastSystemPrompt, Does.Contain("not the rest of the sequence"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Apply"));
        Assert.That(client.LastSystemPrompt, Does.Contain("the rule, tool, or method that fits"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Choose the one that works"));
        Assert.That(client.LastSystemPrompt, Does.Contain("the same program except for one token"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Fill the gap"));
        Assert.That(client.LastSystemPrompt, Does.Contain("What changed"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Write both short versions in the prompt"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not cite the first version's output"));
        Assert.That(client.LastSystemPrompt, Does.Contain("The first prints `7`"));
        Assert.That(client.LastSystemPrompt, Does.Contain("use the Predict slot instead"));
        Assert.That(client.LastSystemPrompt, Does.Contain("The answer must need both versions"));
        Assert.That(client.LastSystemPrompt, Does.Contain("a Predict question with a decoy"));
        Assert.That(client.LastSystemPrompt, Does.Contain("How does the output of the second differ from the first?"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("then ask what the second prints"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Disagree"));
        Assert.That(client.LastSystemPrompt, Does.Contain("two finished attempts"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Define"));
        Assert.That(client.LastSystemPrompt, Does.Contain("short meaning"));
        Assert.That(client.LastSystemPrompt, Does.Contain("A layer is a ___"));
        Assert.That(client.LastSystemPrompt, Does.Contain("What is a selection?"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("What is an environment?"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("in this lesson"));
        Assert.That(client.LastSystemPrompt, Does.Contain("must not state the answer to another question"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Each question stands alone"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not refer to where the knowledge came from"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Сопоставь каждую часть заголовка цикла `for` с её назначением."));
        Assert.That(
            client.LastSystemPrompt,
            Does.Contain("without mentioning the lesson or the topic. Use this form at most once. Names come from the topic or the materials."));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("Matching may appear at most once"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Who is right?"));
        var disagreeAt = client.LastSystemPrompt.IndexOf(
            "- Disagree:",
            StringComparison.Ordinal);
        var matchingAt = client.LastSystemPrompt.IndexOf(
            "- Matching:",
            StringComparison.Ordinal);
        var defineAt = client.LastSystemPrompt.IndexOf(
            "- Define:",
            StringComparison.Ordinal);
        Assert.That(disagreeAt, Is.GreaterThanOrEqualTo(0));
        Assert.That(matchingAt, Is.GreaterThan(disagreeAt));
        Assert.That(defineAt, Is.GreaterThan(matchingAt));
        Assert.That(client.LastUserPrompt, Does.Contain("Question plan (write the questions in this order; each item uses a different part of the topic):"));
        Assert.That(client.LastUserPrompt, Does.Contain("1. Predict, open-text"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Follow the question plan in the user message"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not reorder, drop, or swap them"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Difficulty is how hard each item is"));
        Assert.That(client.LastSystemPrompt, Does.Contain("The question plan names the job"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Challenge is the demand, not the job"));
        Assert.That(client.LastSystemPrompt, Does.Contain("points: integer from 1 to 5"));
        Assert.That(client.LastSystemPrompt, Does.Contain("not on the question plan slot name"));
        Assert.That(client.LastSystemPrompt, Does.Contain("1: recall or recognize one fact, term, definition, or syntax rule"));
        Assert.That(client.LastSystemPrompt, Does.Contain("even when framed as a story, a code snippet, or two students arguing about that rule"));
        Assert.That(client.LastSystemPrompt, Does.Contain("2: one-step calculation, 1–2 step trace, applying one rule to pick a command or next action"));
        Assert.That(client.LastSystemPrompt, Does.Contain("3: trace 3 or more operations in sequence"));
        Assert.That(client.LastSystemPrompt, Does.Contain("check every option independently against a rule or target result"));
        Assert.That(client.LastSystemPrompt, Does.Contain("4–5: trace multiple multi-step programs or branches to compare their outcomes"));
        Assert.That(client.LastSystemPrompt, Does.Contain("A code listing or a two-student dialogue does not raise points"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Most questions are 3 or 4 points; use 5 for multi-branch tracing."));
        Assert.That(client.LastSystemPrompt, Does.Contain("When a question fits two bands, use the lower point value"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Vary points across the quiz"));
        Assert.That(client.LastSystemPrompt, Does.Contain("at most 8 lines"));
        Assert.That(client.LastSystemPrompt, Does.Contain("One nested loop or condition is allowed"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Up to about a third of the questions may use a fair edge"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("Most classroom questions are 1 to 3 points"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("a few simple lines"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("Harder items get higher points"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("4–5: transfer to a new situation (Apply)"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("evaluates two competing attempts or claims by working through both"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("choosing which single command, tool, or method fits a goal"));
        Assert.That(client.LastSystemPrompt, Does.Contain("do not prefix it with a meta-label"));
        Assert.That(client.LastSystemPrompt, Does.Contain("New situation:"));
        Assert.That(client.LastSystemPrompt, Does.Contain("\"acceptedAnswer\": \"4\",\n                  \"points\": 2"));
        Assert.That(client.LastSystemPrompt, Does.Contain("points: required integer from 1 to 5 on every question, after choices or acceptedAnswer"));
    }

    [Test]
    public async Task Generate_AssignPointsOff_OmitsPointsFromPromptAndUsesDefault()
    {
        var client = new FakeLlmChatClient(MixedTypesJson());
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            new QuizGenerationRequest(
                "Year 7 fractions",
                3,
                QuizGenerationDifficulty.OnLevel,
                QuizGenerationQuestionTypes.All,
                AssignPoints: false),
            Settings);

        Assert.That(client.LastSystemPrompt, Does.Contain("Do not include a points field on questions"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("points: integer from 1 to 5"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("1: recall or recognize one fact, term, definition, or syntax rule"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("A code listing or a two-student dialogue does not raise points"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("When a question fits two bands, use the lower point value"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("Vary points across the quiz"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("Most classroom questions are 1 to 3 points"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("Most questions are 1 or 2 points"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("Most questions are 3 or 4 points"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("\"points\": 2"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("points: required integer from 1 to 5"));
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
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var generated = await service.Generate(Request("Year 7 fractions", 2), Settings);

        Assert.That(generated.Questions[0].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
        Assert.That(generated.Questions[1].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public async Task Generate_AllTypesEightQuestions_SendsFullFormPlan()
    {
        var client = new FakeLlmChatClient(MixedTypesJson());
        var service = new QuizGenerationService(client);

        await service.Generate(Request("Equivalent fractions", 8), Settings);

        Assert.That(client.LastUserPrompt, Does.Contain("""
            Question plan (write the questions in this order; each item uses a different part of the topic):
            1. Predict, open-text
            2. Order, order
            3. Diagnose, single-choice
            4. Next step, single-choice
            5. Apply, single-choice
            6. Disagree, single-choice
            7. Matching, matching
            8. Choose the one that works, multiple-choice
            """));
        Assert.That(client.LastUserPrompt, Does.Contain("6. Disagree, single-choice"));
        Assert.That(client.LastUserPrompt.Split("Disagree", StringSplitOptions.None), Has.Length.EqualTo(2));
        Assert.That(client.LastUserPrompt.Split("Matching, matching", StringSplitOptions.None), Has.Length.EqualTo(2));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Define"));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Fill the gap"));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("What changed"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Follow the question plan"));
        Assert.That(client.LastSystemPrompt, Does.Contain("spread of jobs"));
        Assert.That(client.LastSystemPrompt, Does.Contain("one short recall"));
        Assert.That(client.LastSystemPrompt, Does.Contain("one mistake to find"));
        Assert.That(client.LastSystemPrompt, Does.Contain("one transfer"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Most classroom questions are 1 to 3 points"));
        Assert.That(client.LastSystemPrompt, Does.Contain("a few simple lines"));
        Assert.That(client.LastSystemPrompt, Does.Contain("At most one question may use a fair edge"));
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("a typical lesson check of working out a result"));
    }

    [Test]
    public async Task Generate_OpenTextFourQuestions_OmitsUnavailableForms()
    {
        var client = new FakeLlmChatClient(OpenTextJson());
        var service = new QuizGenerationService(client);

        await service.Generate(
            new QuizGenerationRequest(
                "Equivalent fractions",
                4,
                QuizGenerationDifficulty.OnLevel,
                QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(client.LastUserPrompt, Does.Contain("""
            1. Predict, open-text
            2. Diagnose, open-text
            3. Next step, open-text
            4. Apply, open-text
            """));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Order"));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Disagree"));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Define"));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("multiple-choice"));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Choose the one that works"));
    }

    [Test]
    public async Task Generate_MultipleChoiceOnly_RepeatsChooseTheOneThatWorks()
    {
        var client = new FakeLlmChatClient(MixedTypesJson());
        var service = new QuizGenerationService(client);

        await service.Generate(
            Request("Equivalent fractions", 3, QuizGenerationQuestionTypes.MultipleChoice),
            Settings);

        Assert.That(client.LastUserPrompt, Does.Contain("""
            1. Choose the one that works, multiple-choice
            2. Choose the one that works, multiple-choice
            3. Choose the one that works, multiple-choice
            """));
    }

    [TestCase(QuizGenerationDifficulty.Easy, "at most 3 lines, with no nesting", "Do not use edge cases", "Most questions are 1 or 2 points")]
    [TestCase(QuizGenerationDifficulty.OnLevel, "a few simple lines", "At most one question may use a fair edge", "Most classroom questions are 1 to 3 points")]
    [TestCase(QuizGenerationDifficulty.Challenge, "One nested loop or condition is allowed", "Up to about a third of the questions may use a fair edge", "Most questions are 3 or 4 points")]
    public async Task Generate_DifficultyChangesLimits(
        QuizGenerationDifficulty difficulty,
        string sizeMarker,
        string edgeMarker,
        string pointsMarker)
    {
        var client = new FakeLlmChatClient(MixedTypesJson());
        await new QuizGenerationService(client).Generate(
            new QuizGenerationRequest(
                "Equivalent fractions",
                5,
                difficulty,
                QuizGenerationQuestionTypes.All),
            Settings);

        Assert.That(client.LastSystemPrompt, Does.Contain(sizeMarker));
        Assert.That(client.LastSystemPrompt, Does.Contain(edgeMarker));
        Assert.That(client.LastSystemPrompt, Does.Contain(pointsMarker));
        Assert.That(client.LastSystemPrompt, Does.Contain("No tricks"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Follow the question plan"));

        if (difficulty != QuizGenerationDifficulty.Easy)
        {
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("at most 3 lines, with no nesting"));
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("Do not use edge cases"));
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("Most questions are 1 or 2 points"));
        }

        if (difficulty != QuizGenerationDifficulty.OnLevel)
        {
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("a few simple lines"));
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("At most one question may use a fair edge"));
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("Most classroom questions are 1 to 3 points"));
        }

        if (difficulty != QuizGenerationDifficulty.Challenge)
        {
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("One nested loop or condition is allowed"));
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("Up to about a third of the questions may use a fair edge"));
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("Most questions are 3 or 4 points"));
        }
    }

    [Test]
    public async Task Generate_EasyAndChallengePromptsDiffer()
    {
        var easyClient = new FakeLlmChatClient(MixedTypesJson());
        await new QuizGenerationService(easyClient).Generate(
            new QuizGenerationRequest(
                "Equivalent fractions",
                5,
                QuizGenerationDifficulty.Easy,
                QuizGenerationQuestionTypes.All),
            Settings);

        var challengeClient = new FakeLlmChatClient(MixedTypesJson());
        await new QuizGenerationService(challengeClient).Generate(
            new QuizGenerationRequest(
                "Equivalent fractions",
                5,
                QuizGenerationDifficulty.Challenge,
                QuizGenerationQuestionTypes.All),
            Settings);

        Assert.That(easyClient.LastSystemPrompt, Is.Not.EqualTo(challengeClient.LastSystemPrompt));
        Assert.That(easyClient.LastSystemPrompt, Does.Contain("1: recall or recognize one fact"));
        Assert.That(challengeClient.LastSystemPrompt, Does.Contain("1: recall or recognize one fact"));
        Assert.That(easyClient.LastSystemPrompt, Does.Contain("No tricks"));
        Assert.That(challengeClient.LastSystemPrompt, Does.Contain("No tricks"));
        Assert.That(easyClient.LastSystemPrompt, Does.Contain("Follow the question plan"));
        Assert.That(challengeClient.LastSystemPrompt, Does.Contain("Follow the question plan"));
        Assert.That(easyClient.LastSystemPrompt, Does.Contain("Easy is the demand, not the job"));
        Assert.That(challengeClient.LastSystemPrompt, Does.Contain("Challenge is the demand, not the job"));
    }

    [Test]
    public async Task Generate_AllTypesVsSingleChoiceInstructionsDiffer()
    {
        var allClient = new FakeLlmChatClient(MixedTypesJson());
        await new QuizGenerationService(allClient).Generate(
            Request("Fractions", 3, QuizGenerationQuestionTypes.All),
            Settings);

        var singleClient = new FakeLlmChatClient(SingleChoiceJson());
        await new QuizGenerationService(singleClient).Generate(
            Request("Fractions", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings);

        Assert.That(allClient.LastUserPrompt, Does.Contain("Question types: single-choice, multiple-choice, open-text, order, matching"));
        Assert.That(allClient.LastSystemPrompt, Does.Contain("Use only \"single-choice\", \"multiple-choice\", \"open-text\", \"order\", and \"matching\" questions"));
        Assert.That(allClient.LastSystemPrompt, Does.Contain("do not use only one of them"));
        Assert.That(singleClient.LastUserPrompt, Does.Contain("Question types: single-choice"));
        Assert.That(singleClient.LastSystemPrompt, Does.Contain("Use only \"single-choice\" questions"));
        Assert.That(singleClient.LastSystemPrompt, Does.Not.Contain("do not use only one of them"));
    }

    [Test]
    public async Task Generate_TwoTypesOmitsUnselectedTypeInInstructions()
    {
        var client = new FakeLlmChatClient(MixedTypesJson());
        await new QuizGenerationService(client).Generate(
            Request(
                "Fractions",
                3,
                QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.MultipleChoice),
            Settings);

        Assert.That(client.LastUserPrompt, Does.Contain("Question types: single-choice, multiple-choice"));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("open-text"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Use only \"single-choice\" and \"multiple-choice\" questions"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not include other question types"));
        Assert.That(client.LastSystemPrompt, Does.Contain("do not use only one of them"));
    }

    [Test]
    public async Task Generate_AcceptsMarkdownFencedJson()
    {
        const string json = """
            ```json
            {
              "title": "Capitals",
              "questions": [
                {
                  "prompt": "Capital of France?",
                  "type": "open-text",
                  "acceptedAnswer": "Paris"
                }
              ]
            }
            ```
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var generated = await service.Generate(Request("Geography", 1), Settings);

        Assert.That(generated.Title, Is.EqualTo("Capitals"));
        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Capital of France?"));
    }

    [Test]
    public async Task Generate_TruncatesExtraQuestionsToRequestedCount()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient(MixedTypesJson()));

        var generated = await service.Generate(Request("Fractions", 2), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(2));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(generated.Questions[1].Type, Is.EqualTo(QuestionType.MultipleChoice));
    }

    [Test]
    public void Generate_RejectsChoiceQuestionWithFewerThanThreeChoices()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Pick one",
                  "type": "single-choice",
                  "choices": [
                    { "text": "A", "isCorrect": true },
                    { "text": "B", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("One", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("не меньше 3 вариантов"));
    }

    [Test]
    public void Generate_RejectsChoiceQuestionWithTooManyChoices()
    {
        var choiceJson = string.Join(
            ",",
            Enumerable.Range(0, QuizLimits.MaxChoicesPerQuestion + 1)
                .Select(i =>
                    $"{{\"text\":\"C{i}\",\"isCorrect\":{(i == 0 ? "true" : "false")}}}"));
        var json =
            "{\"title\":\"Bad\",\"questions\":[{\"prompt\":\"Pick one\",\"type\":\"single-choice\",\"choices\":["
            + choiceJson
            + "]}]}";
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("One", 1), Settings));
        Assert.That(ex!.Message, Does.Contain($"не больше {QuizLimits.MaxChoicesPerQuestion} вариантов"));
    }

    [Test]
    public void Generate_RejectsDuplicateChoiceText()
    {
        const string json = """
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
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Capitals", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("повторяется текст варианта"));
    }

    [Test]
    public async Task Generate_MapsOrderStepsAndIgnoresIsCorrect()
    {
        const string json = """
            {
              "title": "Layers",
              "questions": [
                {
                  "prompt": "Put these steps in order so only the sky is inverted.",
                  "type": "order",
                  "choices": [
                    { "text": "Select the sky", "isCorrect": true },
                    { "text": "Choose the sky layer" },
                    { "text": "Choose Invert", "isCorrect": true }
                  ]
                }
              ]
            }
            """;
        var generated = await new QuizGenerationService(new FakeLlmChatClient(json, NotAmbiguousAuditJson(1)))
            .Generate(Request("Layers", 1, QuizGenerationQuestionTypes.Order), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.Order));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.Empty);
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Select the sky", "Choose the sky layer", "Choose Invert"]));
        Assert.That(generated.Questions[0].Choices.Select(choice => choice.IsCorrect), Is.All.False);
    }

    [Test]
    public async Task Generate_WithoutOrderQuestions_SkipsAudit()
    {
        var client = new FakeLlmChatClient(OpenTextJson());
        var reported = new List<LlmToolActivity>();
        var service = new QuizGenerationService(client);

        await service.Generate(
            Request("Geography", 1, QuizGenerationQuestionTypes.OpenText),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(client.CallCount, Is.EqualTo(1));
        Assert.That(reported, Is.Empty);
    }

    [Test]
    public async Task Generate_OrderNotAmbiguous_PreservesStepsAndReportsCheckingOrder()
    {
        var client = new FakeLlmChatClient(OrderQuestionJson(), NotAmbiguousAuditJson(1));
        var reported = new List<LlmToolActivity>();
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Layers", 1, QuizGenerationQuestionTypes.Order),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Put these steps in order so only the sky is inverted."));
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Select the sky", "Choose the sky layer", "Choose Invert"]));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.ToolsPerCall[1], Is.Null);
        Assert.That(client.ProgressPerCall[1], Is.Null);
        Assert.That(client.LastSystemPrompt, Does.Contain("json"));
        Assert.That(client.LastSystemPrompt, Does.Contain("linear data-dependency chain"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Keep the same topic, difficulty, language, step count"));
        Assert.That(client.LastSystemPrompt, Does.Contain("do not introduce new syntax or tools"));
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(CheckingOrderStatusOnly));
    }

    [Test]
    public async Task Generate_OrderAmbiguous_ReplacesPromptAndStepsPreservingPoints()
    {
        const string quizJson = """
            {
              "title": "Programs",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "points": 2,
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Put these lines in order so the program prints the sum.",
                  "type": "order",
                  "points": 4,
                  "choices": [
                    { "text": "`a = int(input())`", "isCorrect": true },
                    { "text": "`b = int(input())`" },
                    { "text": "`s = a + b`", "isCorrect": true },
                    { "text": "`print(s)`" }
                  ]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(
            quizJson,
            AmbiguousAuditJson(
                1,
                "Put these lines in order so the program prints the doubled input plus three.",
                "`x = int(input())`",
                "`y = x * 2`",
                "`z = y + 3`",
                "`print(z)`"));
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(Request("Programs", 2), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(2));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
        Assert.That(generated.Questions[0].Points, Is.EqualTo(2));
        Assert.That(generated.Questions[1].Type, Is.EqualTo(QuestionType.Order));
        Assert.That(
            generated.Questions[1].Prompt,
            Is.EqualTo("Put these lines in order so the program prints the doubled input plus three."));
        Assert.That(
            generated.Questions[1].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["`x = int(input())`", "`y = x * 2`", "`z = y + 3`", "`print(z)`"]));
        Assert.That(generated.Questions[1].Choices.Select(choice => choice.IsCorrect), Is.All.False);
        Assert.That(generated.Questions[1].AcceptedAnswer, Is.Empty);
        Assert.That(generated.Questions[1].Points, Is.EqualTo(4));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_MultipleOrderQuestions_ReplacesOnlyFlaggedItem()
    {
        const string quizJson = """
            {
              "title": "Programs",
              "questions": [
                {
                  "prompt": "Order A",
                  "type": "order",
                  "points": 1,
                  "choices": [
                    { "text": "Open the file" },
                    { "text": "Select the sky" },
                    { "text": "Invert" }
                  ]
                },
                {
                  "prompt": "Order B",
                  "type": "order",
                  "points": 2,
                  "choices": [
                    { "text": "`a = int(input())`" },
                    { "text": "`b = int(input())`" },
                    { "text": "`print(a + b)`" }
                  ]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(
            quizJson,
            """
            {
              "results": [
                { "number": 1, "ambiguous": false },
                {
                  "number": 2,
                  "ambiguous": true,
                  "reason": "Steps 1 and 2 can be swapped with the same result.",
                  "prompt": "Put these lines in order so the program prints twice the input.",
                  "choices": [
                    { "text": "`x = int(input())`" },
                    { "text": "`y = x * 2`" },
                    { "text": "`print(y)`" }
                  ]
                }
              ]
            }
            """);
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Programs", 2, QuizGenerationQuestionTypes.Order),
            Settings);

        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Order A"));
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Open the file", "Select the sky", "Invert"]));
        Assert.That(
            generated.Questions[1].Prompt,
            Is.EqualTo("Put these lines in order so the program prints twice the input."));
        Assert.That(
            generated.Questions[1].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["`x = int(input())`", "`y = x * 2`", "`print(y)`"]));
    }

    [Test]
    public async Task Generate_AuditNullResultEntry_AppliesValidRewrite()
    {
        var client = new FakeLlmChatClient(
            OrderQuestionJson(),
            """
            {
              "results": [
                null,
                {
                  "number": 1,
                  "ambiguous": true,
                  "reason": "Steps 1 and 2 can be swapped with the same result.",
                  "prompt": "Put these lines in order so the program prints twice the input.",
                  "choices": [
                    { "text": "`x = int(input())`" },
                    { "text": "`y = x * 2`" },
                    { "text": "`print(y)`" }
                  ]
                }
              ]
            }
            """);
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Layers", 1, QuizGenerationQuestionTypes.Order),
            Settings);

        Assert.That(
            generated.Questions[0].Prompt,
            Is.EqualTo("Put these lines in order so the program prints twice the input."));
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["`x = int(input())`", "`y = x * 2`", "`print(y)`"]));
    }

    [TestCase("{ not json", Description = "malformed JSON")]
    [TestCase(
        """{"results":[{"number":1,"ambiguous":true,"prompt":"Go","choices":[{"text":"A"},{"text":"B"}]}]}""",
        Description = "fewer than 3 steps")]
    [TestCase(
        """{"results":[{"number":1,"ambiguous":true,"prompt":"Go","choices":[{"text":"A"},{"text":"A"},{"text":"B"}]}]}""",
        Description = "duplicate steps")]
    [TestCase(
        """{"results":[{"number":1,"ambiguous":true,"prompt":"  ","choices":[{"text":"A"},{"text":"B"},{"text":"C"}]}]}""",
        Description = "empty prompt")]
    public async Task Generate_InvalidAuditOutput_KeepsOriginalOrderQuestion(string auditJson)
    {
        var client = new FakeLlmChatClient(OrderQuestionJson(), auditJson);
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Layers", 1, QuizGenerationQuestionTypes.Order),
            Settings);

        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Put these steps in order so only the sky is inverted."));
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Select the sky", "Choose the sky layer", "Choose Invert"]));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_AuditThrows_KeepsOriginalOrderQuestion()
    {
        var client = new FakeLlmChatClient(OrderQuestionJson())
        {
            ExceptionOnCall = new InvalidOperationException("provider down"),
            ExceptionAtCallNumber = 2
        };
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Layers", 1, QuizGenerationQuestionTypes.Order),
            Settings);

        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Put these steps in order so only the sky is inverted."));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public void Generate_CancellationDuringAudit_Propagates()
    {
        using var cts = new CancellationTokenSource();
        var client = new FakeLlmChatClient(OrderQuestionJson(), NotAmbiguousAuditJson(1))
        {
            BeforeCall = n =>
            {
                if (n == 2)
                {
                    cts.Cancel();
                }
            }
        };
        var service = new QuizGenerationService(client);

        Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.Generate(
                Request("Layers", 1, QuizGenerationQuestionTypes.Order),
                Settings,
                cancellationToken: cts.Token));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_RepairThenOrder_RunsAuditAfterRepairing()
    {
        const string badJson = "{ not json";
        var client = new FakeLlmChatClient(badJson, OrderQuestionJson(), NotAmbiguousAuditJson(1));
        var reported = new List<LlmToolActivity>();
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Layers", 1, QuizGenerationQuestionTypes.Order),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.Order));
        Assert.That(client.CallCount, Is.EqualTo(3));
        Assert.That(client.ToolsPerCall[1], Is.Null);
        Assert.That(client.ProgressPerCall[1], Is.Null);
        Assert.That(client.ToolsPerCall[2], Is.Null);
        Assert.That(client.ProgressPerCall[2], Is.Null);
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(RepairThenCheckingOrder));
    }

    [Test]
    public void Generate_RejectsOrderWithTooFewSteps()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Put these in order.",
                  "type": "order",
                  "choices": [
                    { "text": "First" },
                    { "text": "Second" }
                  ]
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Order", 1, QuizGenerationQuestionTypes.Order), Settings));
        Assert.That(ex!.Message, Does.Contain("от 3 до 5 шагов"));
    }

    [Test]
    public void Generate_RejectsOrderWithTooManySteps()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Put these in order.",
                  "type": "order",
                  "choices": [
                    { "text": "One" },
                    { "text": "Two" },
                    { "text": "Three" },
                    { "text": "Four" },
                    { "text": "Five" },
                    { "text": "Six" }
                  ]
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Order", 1, QuizGenerationQuestionTypes.Order), Settings));
        Assert.That(ex!.Message, Does.Contain("от 3 до 5 шагов"));
    }

    [Test]
    public async Task Generate_WithoutOrderType_OmitsOrderForm()
    {
        var client = new FakeLlmChatClient(MixedTypesJson());
        var service = new QuizGenerationService(client);

        await service.Generate(
            Request(
                "Equivalent fractions",
                8,
                QuizGenerationQuestionTypes.SingleChoice | QuizGenerationQuestionTypes.MultipleChoice | QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(client.LastUserPrompt, Does.Not.Contain("Order, order"));
        Assert.That(client.LastUserPrompt, Does.Contain("2. Diagnose, single-choice"));
    }

    [Test]
    public async Task Generate_WithoutMatchingType_OmitsMatchingForm()
    {
        var client = new FakeLlmChatClient(MixedTypesJson());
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

        Assert.That(client.LastUserPrompt, Does.Not.Contain("Matching, matching"));
        Assert.That(client.LastUserPrompt, Does.Contain("""
            6. Disagree, single-choice
            7. Choose the one that works, multiple-choice
            8. Define, single-choice
            """));
    }

    [Test]
    public async Task Generate_AllTypesTwelveQuestions_KeepsOnceFormsOnce()
    {
        var client = new FakeLlmChatClient(MixedTypesJson());
        var service = new QuizGenerationService(client);

        await service.Generate(Request("Equivalent fractions", 12), Settings);

        Assert.That(client.LastUserPrompt, Does.Contain("""
            1. Predict, open-text
            2. Order, order
            3. Diagnose, single-choice
            4. Next step, single-choice
            5. Apply, single-choice
            6. Disagree, single-choice
            7. Matching, matching
            8. Choose the one that works, multiple-choice
            9. Fill the gap, open-text
            10. What changed, single-choice
            11. Predict, open-text
            12. Order, order
            """));
        Assert.That(client.LastUserPrompt.Split("Matching, matching", StringSplitOptions.None), Has.Length.EqualTo(2));
        Assert.That(client.LastUserPrompt.Split("Disagree, single-choice", StringSplitOptions.None), Has.Length.EqualTo(2));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Define"));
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
        var generated = await new QuizGenerationService(new FakeLlmChatClient(json))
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

    [Test]
    public void Generate_RejectsMatchingWithTooFewPairs()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Match these.",
                  "type": "matching",
                  "choices": [
                    { "text": "A", "match": "one" },
                    { "text": "B", "match": "two" }
                  ]
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Match", 1, QuizGenerationQuestionTypes.Matching), Settings));
        Assert.That(
            ex!.Message,
            Does.Contain(
                $"от {QuizGenerationService.MinGeneratedChoiceCount} до {QuizGenerationService.MaxGeneratedMatchingPairCount} пар"));
    }

    [Test]
    public void Generate_RejectsMatchingWithTooManyPairs()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Match these.",
                  "type": "matching",
                  "choices": [
                    { "text": "A", "match": "one" },
                    { "text": "B", "match": "two" },
                    { "text": "C", "match": "three" },
                    { "text": "D", "match": "four" },
                    { "text": "E", "match": "five" },
                    { "text": "F", "match": "six" },
                    { "text": "G", "match": "seven" }
                  ]
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Match", 1, QuizGenerationQuestionTypes.Matching), Settings));
        Assert.That(
            ex!.Message,
            Does.Contain(
                $"от {QuizGenerationService.MinGeneratedChoiceCount} до {QuizGenerationService.MaxGeneratedMatchingPairCount} пар"));
    }

    [Test]
    public void Generate_RejectsMatchingWithMissingMatch()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Match these.",
                  "type": "matching",
                  "choices": [
                    { "text": "A", "match": "one" },
                    { "text": "B" },
                    { "text": "C", "match": "three" }
                  ]
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Match", 1, QuizGenerationQuestionTypes.Matching), Settings));
        Assert.That(ex!.Message, Does.Contain("нет значения"));
    }

    [Test]
    public void Generate_RejectsMatchingWithDuplicateTerms()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Match these.",
                  "type": "matching",
                  "choices": [
                    { "text": "layer", "match": "one stack of pixels" },
                    { "text": "Layer", "match": "a sheet in the file" },
                    { "text": "selection", "match": "the part tools affect" }
                  ]
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Match", 1, QuizGenerationQuestionTypes.Matching), Settings));
        Assert.That(ex!.Message, Does.Contain("повторяются термины"));
    }

    [Test]
    public void Generate_RejectsMatchingWithDuplicateMeanings()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Match these.",
                  "type": "matching",
                  "choices": [
                    { "text": "layer", "match": "one stack of pixels" },
                    { "text": "background", "match": "One stack of pixels" },
                    { "text": "selection", "match": "the part tools affect" }
                  ]
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Match", 1, QuizGenerationQuestionTypes.Matching), Settings));
        Assert.That(ex!.Message, Does.Contain("повторяются значения"));
    }

    [Test]
    public void Generate_RejectsUnsupportedQuestionType()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                { "prompt": "Is this true?", "type": "true-false", "choices": [] }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Logic", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("неподдерживаемый тип"));
    }

    [Test]
    public void Generate_RejectsSingleChoiceWithTwoCorrectAnswers()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Pick one",
                  "type": "single-choice",
                  "choices": [
                    { "text": "A", "isCorrect": true },
                    { "text": "B", "isCorrect": true },
                    { "text": "C", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("One", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("ровно один верный вариант"));
    }

    [Test]
    public void Generate_RejectsOpenTextWithoutAcceptedAnswer()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                { "prompt": "Explain gravity", "type": "open-text" }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Science", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("верного ответа"));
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
        var client = new FakeLlmChatClient(OpenTextJson(acceptedAnswer));
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Geography", 1, QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo(acceptedAnswer));
        Assert.That(client.CallCount, Is.EqualTo(1));
    }

    [Test]
    public async Task Generate_NormalizesOpenTextWhiteSpaceBetweenTwoTokens()
    {
        var generated = await new QuizGenerationService(new FakeLlmChatClient(OpenTextJson("синтез  речи")))
            .Generate(Request("AI", 1, QuizGenerationQuestionTypes.OpenText), Settings);

        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("синтез речи"));
    }

    [TestCase("the Pacific Ocean")]
    [TestCase("one half exactly")]
    public async Task Generate_DropsOpenTextWithMoreThanTwoTokens(string acceptedAnswer)
    {
        var client = new FakeLlmChatClient(ChoiceThenOpenTextJson(acceptedAnswer));
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(Request("Mixed", 2), Settings);

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(client.CallCount, Is.EqualTo(1));
    }

    [Test]
    public void Generate_RejectsQuizWhenEveryOpenTextAnswerIsDropped()
    {
        var client = new FakeLlmChatClient(OpenTextJson("the Pacific Ocean"));
        var service = new QuizGenerationService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Fractions", 1, QuizGenerationQuestionTypes.OpenText), Settings));
        Assert.That(ex!.Message, Does.Contain("не больше двух токенов"));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("не больше двух токенов"));
        Assert.That(client.UserPrompts[1], Does.Contain("Topic and focus:"));
        Assert.That(client.UserPrompts[1], Does.Contain("Fractions"));
    }

    [Test]
    public void Generate_RejectsEmptyModelContent()
    {
        var client = new FakeLlmChatClient("   ");
        var service = new QuizGenerationService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Anything", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("пустой"));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("(empty)"));
        Assert.That(client.UserPrompts[1], Does.Contain("Original request:"));
        Assert.That(client.UserPrompts[1], Does.Contain("Anything"));
    }

    [Test]
    public async Task Generate_RetriesOnceAfterInvalidJsonAndSucceeds()
    {
        const string badJson = "{ not json";
        var client = new FakeLlmChatClient(badJson, SingleChoiceJson());
        var reported = new List<LlmToolActivity>();
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(generated.Title, Is.EqualTo("Fractions"));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts, Has.Count.EqualTo(2));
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
            Is.EqualTo(RepairStatusOnly));
    }

    [Test]
    public async Task Generate_RetriesOnceAfterValidationErrorAndSucceeds()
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
        var client = new FakeLlmChatClient(duplicateChoices, SingleChoiceJson());
        var reported = new List<LlmToolActivity>();
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("повторяется текст варианта"));
        Assert.That(client.UserPrompts[1], Does.Contain("Paris"));
        Assert.That(client.UserPrompts[1], Does.Contain("Original request:"));
        Assert.That(client.UserPrompts[1], Does.Contain("Capitals"));
        Assert.That(client.ToolsPerCall[1], Is.Null);
        Assert.That(client.ProgressPerCall[0], Is.Not.Null);
        Assert.That(client.ProgressPerCall[1], Is.Null);
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(RepairStatusOnly));
    }

    [Test]
    public void Generate_RetriesOnceThenThrowsWhenRepairStillInvalid()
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
        var client = new FakeLlmChatClient(duplicateChoices, duplicateChoices);
        var service = new QuizGenerationService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice), Settings));
        Assert.That(ex!.Message, Does.Contain("повторяется текст варианта"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_DoesNotRetryWhenFirstResponseIsValid()
    {
        var client = new FakeLlmChatClient(SingleChoiceJson());
        var reported = new List<LlmToolActivity>();
        var service = new QuizGenerationService(client);

        await service.Generate(
            Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(client.CallCount, Is.EqualTo(1));
        Assert.That(client.ProgressPerCall[0], Is.Not.Null);
        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Generate_RejectsEmptyPrompt()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient("{}"));

        Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("  ", 1), Settings));
    }

    [Test]
    public void Generate_RejectsEmptyQuestionTypes()
    {
        var client = new FakeLlmChatClient("{}");
        var service = new QuizGenerationService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(
                new QuizGenerationRequest(
                    "Fractions",
                    1,
                    QuizGenerationDifficulty.OnLevel,
                    QuizGenerationQuestionTypes.None),
                Settings));
        Assert.That(ex!.Message, Does.Contain("тип вопросов"));
        Assert.That(client.CallCount, Is.EqualTo(0));
    }

    [Test]
    public void Generate_RejectsMissingSettings()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient("{}"));

        Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Fractions", 1), LlmSettings.Empty));
    }

    [Test]
    public async Task Generate_WithoutMaterials_DoesNotAttachTools()
    {
        var client = new FakeLlmChatClient(MixedTypesJson());
        var service = new QuizGenerationService(client);

        await service.Generate(Request("Year 7 fractions", 3), Settings);

        Assert.That(client.LastTools, Is.Null);
        Assert.That(client.LastSystemPrompt, Does.Not.Contain("list_files"));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Materials folder"));
        Assert.That(client.CallCount, Is.EqualTo(1));
    }

    [Test]
    public async Task Generate_WithMaterialsFolder_AttachesToolsAndMentionsThemInPrompts()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "syllabus.md"), "Equivalent fractions\n");
        var client = new FakeLlmChatClient(MixedTypesJson()) { ExecuteListFiles = true };
        try
        {
            var reported = new List<LlmToolActivity>();
            var generated = await new QuizGenerationService(client).Generate(
                Request("Year 7 fractions", 3, materialsFolderPath: folder),
                Settings,
                toolProgress: new CollectingProgress(reported));

            Assert.That(generated.Title, Is.EqualTo("Fractions"));
            Assert.That(client.LastTools, Is.Not.Null);
            Assert.That(client.LastTools!.Tools.Select(tool => tool.Name), Does.Contain("grep"));
            Assert.That(client.LastSystemPrompt, Does.Contain("list_files"));
            Assert.That(client.LastSystemPrompt, Does.Contain("grep"));
            Assert.That(client.LastSystemPrompt, Does.Contain("read_file"));
            Assert.That(client.LastSystemPrompt, Does.Contain("Names, terms, notation, commands, and wording come from the materials"));
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("StepInDev"));
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("is_free_left"));
            Assert.That(client.LastSystemPrompt, Does.Not.Contain("----- AGENTS.md -----"));
            Assert.That(client.LastUserPrompt, Does.Contain("Materials folder"));
            Assert.That(client.LastUserPrompt, Does.Contain("Names, terms, and notation in the questions come from those lines"));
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
                Request("Fractions", 1, materialsFolderPath: missing),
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
        var client = new FakeLlmChatClient(MixedTypesJson());
        try
        {
            await new QuizGenerationService(client).Generate(
                Request("Year 7 fractions", 3, materialsFolderPath: folder),
                Settings);

            var prompt = client.LastSystemPrompt;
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
            Assert.That(client.LastUserPrompt, Does.Not.Contain("fill(0, 80, 255)"));
            Assert.That(client.CallCount, Is.EqualTo(1));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public async Task Generate_WithRootAgentsFile_ForwardsTeacherInstructionsToOrderAudit()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "syllabus.md"), "Program lines\n");
        await File.WriteAllTextAsync(
            Path.Combine(folder, "AGENTS.md"),
            "Avoid asking which colour fill(0, 80, 255) produces.\n");
        var client = new FakeLlmChatClient(OrderQuestionJson(), NotAmbiguousAuditJson(1));
        try
        {
            await new QuizGenerationService(client).Generate(
                Request("Layers", 1, QuizGenerationQuestionTypes.Order, materialsFolderPath: folder),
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
        var client = new FakeLlmChatClient(MixedTypesJson());
        try
        {
            await new QuizGenerationService(client).Generate(
                Request("Year 7 fractions", 3, materialsFolderPath: folder),
                Settings);

            Assert.That(client.LastSystemPrompt, Does.Not.Contain("----- AGENTS.md -----"));
            Assert.That(client.CallCount, Is.EqualTo(1));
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
                    Request("Fractions", 1, materialsFolderPath: folder),
                    Settings));

            Assert.That(ex!.Message, Does.Contain("AGENTS.md"));
            Assert.That(ex.Message, Does.Contain("16 КБ"));
            Assert.That(client.CallCount, Is.EqualTo(0));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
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

    private static QuizGenerationRequest Request(
        string prompt,
        int questionCount,
        QuizGenerationQuestionTypes questionTypes = QuizGenerationQuestionTypes.All,
        string? materialsFolderPath = null)
    {
        return new QuizGenerationRequest(
            prompt,
            questionCount,
            QuizGenerationDifficulty.OnLevel,
            questionTypes,
            materialsFolderPath);
    }

    private static string MixedTypesJson()
    {
        return """
            {
              "title": "Fractions",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "points": 2,
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false },
                    { "text": "1/4", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Select equivalent fractions.",
                  "type": "multiple-choice",
                  "points": 3,
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "3/6", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "3/4", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Write one half as a decimal.",
                  "type": "open-text",
                  "points": 1,
                  "acceptedAnswer": "0.5"
                }
              ]
            }
            """;
    }

    private static string SingleChoiceJson()
    {
        return """
            {
              "title": "Fractions",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false },
                    { "text": "1/4", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
    }

    private static string OpenTextJson(string acceptedAnswer = "0.5")
    {
        return $$"""
            {
              "title": "Fractions",
              "questions": [
                {
                  "prompt": "Write one half as a decimal.",
                  "type": "open-text",
                  "acceptedAnswer": "{{acceptedAnswer}}"
                }
              ]
            }
            """;
    }

    private static string OrderQuestionJson(
        string prompt = "Put these steps in order so only the sky is inverted.",
        params string[] steps)
    {
        if (steps.Length == 0)
        {
            steps = ["Select the sky", "Choose the sky layer", "Choose Invert"];
        }

        var choices = string.Join(
            ",\n                    ",
            steps.Select(step => $"{{ \"text\": {System.Text.Json.JsonSerializer.Serialize(step)} }}"));
        var escapedPrompt = System.Text.Json.JsonSerializer.Serialize(prompt);
        return $$"""
            {
              "title": "Layers",
              "questions": [
                {
                  "prompt": {{escapedPrompt}},
                  "type": "order",
                  "points": 1,
                  "choices": [
                    {{choices}}
                  ]
                }
              ]
            }
            """;
    }

    private static string NotAmbiguousAuditJson(params int[] numbers)
    {
        var items = numbers.Length == 0
            ? "{ \"number\": 1, \"ambiguous\": false }"
            : string.Join(",\n    ", numbers.Select(number => $"{{ \"number\": {number}, \"ambiguous\": false }}"));
        return $$"""
            {
              "results": [
                {{items}}
              ]
            }
            """;
    }

    private static string AmbiguousAuditJson(int number, string prompt, params string[] steps)
    {
        var choices = string.Join(
            ",\n        ",
            steps.Select(step => $"{{ \"text\": {System.Text.Json.JsonSerializer.Serialize(step)} }}"));
        var escapedPrompt = System.Text.Json.JsonSerializer.Serialize(prompt);
        return $$"""
            {
              "results": [
                {
                  "number": {{number}},
                  "ambiguous": true,
                  "reason": "Steps 1 and 2 can be swapped with the same result.",
                  "prompt": {{escapedPrompt}},
                  "choices": [
                    {{choices}}
                  ]
                }
              ]
            }
            """;
    }

    private static string ChoiceThenOpenTextJson(string acceptedAnswer)
    {
        return $$"""
            {
              "title": "Mixed",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false },
                    { "text": "1/4", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Write one half as a decimal.",
                  "type": "open-text",
                  "acceptedAnswer": "{{acceptedAnswer}}"
                }
              ]
            }
            """;
    }

    private sealed class FakeLlmChatClient : ILlmChatClient
    {
        private readonly Queue<string> _responses;

        public FakeLlmChatClient(params string[] responses)
        {
            Assert.That(responses, Is.Not.Empty);
            _responses = new Queue<string>(responses);
        }

        public bool ExecuteListFiles { get; init; }

        public int CallCount { get; private set; }

        public string LastSystemPrompt { get; private set; } = string.Empty;

        public string LastUserPrompt { get; private set; } = string.Empty;

        public ILlmToolSession? LastTools { get; private set; }

        public string LastToolResult { get; private set; } = string.Empty;

        public List<string> SystemPrompts { get; } = [];

        public List<string> UserPrompts { get; } = [];

        public List<ILlmToolSession?> ToolsPerCall { get; } = [];

        public List<IProgress<LlmToolActivity>?> ProgressPerCall { get; } = [];

        public Action<int>? BeforeCall { get; init; }

        public Exception? ExceptionOnCall { get; init; }

        public int ExceptionAtCallNumber { get; init; } = -1;

        public async Task<string> CompleteJsonAsync(
            string systemPrompt,
            string userPrompt,
            LlmSettings settings,
            ILlmToolSession? tools = null,
            IProgress<LlmToolActivity>? progress = null,
            string? writingStatus = null,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastSystemPrompt = systemPrompt;
            LastUserPrompt = userPrompt;
            LastTools = tools;
            SystemPrompts.Add(systemPrompt);
            UserPrompts.Add(userPrompt);
            ToolsPerCall.Add(tools);
            ProgressPerCall.Add(progress);
            Assert.That(systemPrompt, Does.Contain("json"));
            BeforeCall?.Invoke(CallCount);
            if (ExceptionOnCall is not null && CallCount == ExceptionAtCallNumber)
            {
                throw ExceptionOnCall;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (ExecuteListFiles && tools is not null)
            {
                LastToolResult = await tools.ExecuteAsync("list_files", "{}", cancellationToken);
            }

            if (_responses.Count == 0)
            {
                Assert.Fail("FakeLlmChatClient has no more responses.");
            }

            var content = _responses.Dequeue();
            if (_responses.Count == 0)
            {
                _responses.Enqueue(content);
            }

            return content;
        }
    }

    private sealed class CollectingProgress(List<LlmToolActivity> items) : IProgress<LlmToolActivity>
    {
        public void Report(LlmToolActivity value) => items.Add(value);
    }
}
