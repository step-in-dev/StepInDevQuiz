using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class GeneratedOrderQuestionAuditorTests
{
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
        Assert.That(client.ReasoningEffortsPerCall[0], Is.EqualTo(LlmReasoningEffort.None));
        Assert.That(client.ReasoningEffortsPerCall[1], Is.EqualTo(LlmReasoningEffort.Low));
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
}
