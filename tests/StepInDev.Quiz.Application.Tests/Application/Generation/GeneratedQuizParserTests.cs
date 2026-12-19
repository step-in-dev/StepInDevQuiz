using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class GeneratedQuizParserTests
{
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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

        var generated = await service.Generate(Request("Geography", 1), Settings);

        Assert.That(generated.Title, Is.EqualTo("Capitals"));
        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Capital of France?"));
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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Capitals", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("повторяется текст варианта"));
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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Order", 1, QuizGenerationQuestionTypes.Order), Settings));
        Assert.That(ex!.Message, Does.Contain("от 3 до 5 шагов"));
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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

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
        var client = new FakeLlmChatClient(json, json);
        var service = new QuizGenerationService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Logic", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("неподдерживаемый тип"));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("failed validation"));
        Assert.That(client.UserPrompts[1], Does.Contain("неподдерживаемый тип"));
    }

    [Test]
    public async Task Generate_AllUnknownTypes_RepairedOnceThenSucceeds()
    {
        const string badJson = """{"title":"Bad","questions":[{"prompt":"Is this true?","type":"true-false","choices":[]}]}""";
        var client = new FakeLlmChatClient(badJson, SingleChoiceJson(), OkAuditJson(1));
        var reported = new List<LlmToolActivity>();

        var generated = await new QuizGenerationService(client).Generate(
            Request("Logic", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
        Assert.That(client.CallCount, Is.EqualTo(3));
        Assert.That(client.UserPrompts[1], Does.Contain("failed validation"));
        Assert.That(client.UserPrompts[1], Does.Contain("неподдерживаемый тип"));
        Assert.That(client.ReasoningEffortsPerCall[1], Is.EqualTo(LlmReasoningEffort.Low));
        Assert.That(client.ReasoningEffortsPerCall[2], Is.EqualTo(LlmReasoningEffort.Medium));
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(RepairThenCheckingQuestions));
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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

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
        var service = new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Science", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("верного ответа"));
    }

    [Test]
    public void Generate_RejectsQuizWhenEveryOpenTextAnswerIsDropped()
    {
        var client = new FakeLlmChatClient(OpenTextJson("the Pacific Ocean"), OkAuditJson(1));
        var service = new QuizGenerationService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(Request("Fractions", 1, QuizGenerationQuestionTypes.OpenText), Settings));
        Assert.That(ex!.Message, Does.Contain("не больше двух токенов"));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.ReasoningEffortsPerCall[1], Is.EqualTo(LlmReasoningEffort.Medium));
        Assert.That(client.UserPrompts[1], Does.Contain("\"validationError\""));
        Assert.That(client.UserPrompts[1], Does.Contain("не больше двух токенов"));
        Assert.That(client.UserPrompts[1], Does.Not.Contain("Original request:"));
    }

    [Test]
    public void Generate_RejectsEmptyModelContent()
    {
        var client = new FakeLlmChatClient("   ") { RepeatLastResponse = true };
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
    public void DeserializeAndParse_IgnoresOptionalWorkField()
    {
        const string json = """
            {
              "title": "Trace check",
              "questions": [
                {
                  "prompt": "Pick one half.",
                  "type": "single-choice",
                  "work": "2/4 = 1/2 (T), others F",
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false }
                  ],
                  "points": 1
                },
                {
                  "prompt": "Pick all equal to 6.",
                  "type": "multiple-choice",
                  "work": "2*3=6 (T), 4+2=6 (T), 5+2=7 (F)",
                  "choices": [
                    { "text": "2 * 3", "isCorrect": true },
                    { "text": "4 + 2", "isCorrect": true },
                    { "text": "5 + 2", "isCorrect": false }
                  ],
                  "points": 2
                },
                {
                  "prompt": "Compute 2 + 2.",
                  "type": "open-text",
                  "work": "2+2=4",
                  "openTextRule": { "mode": "numeric" },
                  "acceptedAnswer": "4",
                  "points": 1
                },
                {
                  "prompt": "Put steps in order.",
                  "type": "order",
                  "work": "open->edit->save; unique",
                  "choices": [
                    { "text": "Open" },
                    { "text": "Edit" },
                    { "text": "Save" }
                  ],
                  "points": 2
                },
                {
                  "prompt": "Match terms.",
                  "type": "matching",
                  "work": "3 distinct pairs",
                  "choices": [
                    { "text": "A", "match": "First" },
                    { "text": "B", "match": "Second" },
                    { "text": "C", "match": "Third" }
                  ],
                  "points": 1
                }
              ]
            }
            """;

        var draft = GeneratedQuizDraftParser.ParseQuizDraft(json, 5, assignPoints: true);

        Assert.That(draft.Title, Is.EqualTo("Trace check"));
        Assert.That(draft.Slots, Has.Count.EqualTo(5));
        foreach (var slot in draft.Slots)
        {
            Assert.That(slot.ValidationError, Is.Null);
            Assert.That(slot.Question, Is.Not.Null);
            Assert.That(slot.Question!.Prompt, Does.Not.Contain("work"));
            Assert.That(slot.Question.AcceptedAnswer, Does.Not.Contain("2+2=4"));
            Assert.That(slot.Question.Choices.Select(c => c.Text), Has.None.Contains("work"));
        }

        Assert.That(draft.Slots[2].Question!.AcceptedAnswer, Is.EqualTo("4"));
        Assert.That(draft.Slots[2].Question!.OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
    }
}
