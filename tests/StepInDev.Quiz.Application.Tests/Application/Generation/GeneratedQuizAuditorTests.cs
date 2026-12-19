using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class GeneratedQuizAuditorTests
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
                  "choices": [{ "text": "Select the sky", "isCorrect": true }, { "text": "Choose the sky layer" }, { "text": "Choose Invert", "isCorrect": true }]
                }
              ]
            }
            """;
        var generated = await new QuizGenerationService(new FakeLlmChatClient(json, OkAuditJson(1)))
            .Generate(Request("Layers", 1, QuizGenerationQuestionTypes.Order), Settings);

        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.Order));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.Empty);
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Select the sky", "Choose the sky layer", "Choose Invert"]));
        Assert.That(generated.Questions[0].Choices.Select(choice => choice.IsCorrect), Is.All.False);
    }

    [Test]
    public async Task Generate_OrderNotFlagged_PreservesStepsAndReportsCheckingQuestions()
    {
        var client = new FakeLlmChatClient(OrderQuestionJson(), OkAuditJson(1));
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
        Assert.That(client.ReasoningEffortsPerCall[0], Is.EqualTo(LlmReasoningEffort.Low));
        Assert.That(client.ReasoningEffortsPerCall[1], Is.EqualTo(LlmReasoningEffort.Medium));
        Assert.That(client.ToolsPerCall[1], Is.Null);
        Assert.That(client.ProgressPerCall[1], Is.Null);
        Assert.That(client.SystemPrompts[1], Does.Contain("json"));
        Assert.That(client.SystemPrompts[1], Does.Contain("linear data-dependency chain"));
        Assert.That(client.SystemPrompts[1], Does.Contain("i = n - n"));
        Assert.That(client.SystemPrompts[1], Does.Contain("artificial trick written only to fake a dependency"));
        Assert.That(client.SystemPrompts[1], Does.Contain("already given in the prompt"));
        Assert.That(client.SystemPrompts[1], Does.Contain("countdown"));
        Assert.That(client.SystemPrompts[1], Does.Contain("Keep the same type, topic, difficulty, and language"));
        Assert.That(client.SystemPrompts[1], Does.Contain("do not introduce constructs foreign to the topic"));
        Assert.That(client.SystemPrompts[1], Does.Contain("{ \"number\": 1, \"ok\": true, \"tier\": \"recall\" }"));
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(CheckingQuestionsStatusOnly));
    }

    [Test]
    public async Task Generate_NonOrderQuestion_IsAuditedAndPreservedWhenOk()
    {
        var client = new FakeLlmChatClient(OpenTextJson(), OkAuditJson(1));
        var reported = new List<LlmToolActivity>();
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Geography", 1, QuizGenerationQuestionTypes.OpenText),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("0.5"));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.ReasoningEffortsPerCall[1], Is.EqualTo(LlmReasoningEffort.Medium));
        Assert.That(client.UserPrompts[1], Does.Contain("\"type\":\"open-text\""));
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(CheckingQuestionsStatusOnly));
    }

    [Test]
    public async Task Generate_OpenTextWithExtras_AuditPayloadIncludesAdditionalAcceptedAnswers()
    {
        const string quizJson = """
            { "title": "Science", "questions": [{ "prompt": "Верно ли утверждение?", "type": "open-text", "openTextRule": { "mode": "text", "additionalAcceptedAnswers": ["Истина"] }, "acceptedAnswer": "True" }] }
            """;
        var client = new FakeLlmChatClient(quizJson, OkAuditJson(1));

        await new QuizGenerationService(client).Generate(Request("Science", 1, QuizGenerationQuestionTypes.OpenText), Settings);

        Assert.That(client.UserPrompts[1], Does.Contain("\"mode\":\"text\""));
        Assert.That(client.UserPrompts[1], Does.Contain("\"additionalAcceptedAnswers\":[\"Истина\"]"));
        Assert.That(client.SystemPrompts[1], Does.Contain("always include \"openTextRule\""));
    }

    [Test]
    public async Task Generate_OrderFlagged_ReplacesPromptAndStepsPreservingPoints()
    {
        const string quizJson = """
            {
              "title": "Programs",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "points": 2,
                  "choices": [{ "text": "2/4", "isCorrect": true }, { "text": "1/3", "isCorrect": false }, { "text": "2/3", "isCorrect": false }]
                },
                {
                  "prompt": "Put these lines in order so the program prints the sum.",
                  "type": "order",
                  "points": 4,
                  "choices": [{ "text": "`a = int(input())`", "isCorrect": true }, { "text": "`b = int(input())`" }, { "text": "`s = a + b`", "isCorrect": true }, { "text": "`print(s)`" }]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(
            quizJson,
            FixedOrderAuditJson(
                2,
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
        Assert.That(generated.Questions[1].Points, Is.EqualTo(3));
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
                  "choices": [{ "text": "Open the file" }, { "text": "Select the sky" }, { "text": "Invert" }]
                },
                {
                  "prompt": "Order B",
                  "type": "order",
                  "points": 2,
                  "choices": [{ "text": "`a = int(input())`" }, { "text": "`b = int(input())`" }, { "text": "`print(a + b)`" }]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(
            quizJson,
            """
            {
              "results": [
                { "number": 1, "ok": true },
                {
                  "number": 2,
                  "ok": false,
                  "reason": "Steps 1 and 2 can be swapped with the same result.",
                  "prompt": "Put these lines in order so the program prints twice the input.",
                  "choices": [{ "text": "`x = int(input())`" }, { "text": "`y = x * 2`" }, { "text": "`print(y)`" }]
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
                  "ok": false,
                  "reason": "Steps 1 and 2 can be swapped with the same result.",
                  "prompt": "Put these lines in order so the program prints twice the input.",
                  "choices": [{ "text": "`x = int(input())`" }, { "text": "`y = x * 2`" }, { "text": "`print(y)`" }]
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
    [TestCase("""{"results":[]}""", Description = "empty results")]
    [TestCase(
        """{"results":[{"number":1,"prompt":"Go","choices":[{"text":"A"},{"text":"B"},{"text":"C"}]}]}""",
        Description = "missing ok field")]
    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"Go","choices":[{"text":"A"},{"text":"B"}]}]}""",
        Description = "fewer than 3 steps")]
    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"Go","choices":[{"text":"A"},{"text":"A"},{"text":"B"}]}]}""",
        Description = "duplicate steps")]
    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"  ","choices":[{"text":"A"},{"text":"B"},{"text":"C"}]}]}""",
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
            ExceptionAtCallNumbers = [2]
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
        var client = new FakeLlmChatClient(OrderQuestionJson(), OkAuditJson(1))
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
    public async Task Generate_RepairThenAudit_RunsAuditAfterRepairing()
    {
        const string badJson = "{ not json";
        var client = new FakeLlmChatClient(badJson, OrderQuestionJson(), OkAuditJson(1));
        var reported = new List<LlmToolActivity>();
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Layers", 1, QuizGenerationQuestionTypes.Order),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.Order));
        Assert.That(client.CallCount, Is.EqualTo(3));
        Assert.That(client.ReasoningEffortsPerCall[0], Is.EqualTo(LlmReasoningEffort.Low));
        Assert.That(client.ReasoningEffortsPerCall[1], Is.EqualTo(LlmReasoningEffort.Low));
        Assert.That(client.ReasoningEffortsPerCall[2], Is.EqualTo(LlmReasoningEffort.Medium));
        Assert.That(client.ToolsPerCall[1], Is.Null);
        Assert.That(client.ProgressPerCall[1], Is.Null);
        Assert.That(client.ToolsPerCall[2], Is.Null);
        Assert.That(client.ProgressPerCall[2], Is.Null);
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(RepairThenCheckingQuestions));
    }

    [Test]
    public async Task Generate_OpenTextPromptModeMismatch_RewritesPromptKeepingNumeric()
    {
        var auditJson = FixedOpenTextAuditJson(
            1,
            "Что выведет программа? Запиши последнее напечатанное число.\n```python\ni = 1\nwhile i <= 4:\n    print(i)\n    i = i + 1\n```",
            "4",
            """{ "mode": "numeric" }""");
        var client = new FakeLlmChatClient(LoopPrintQuizJson(), auditJson);
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Python loops", 1, QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(generated.Questions[0].Prompt, Does.Contain("последнее напечатанное число"));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("4"));
        Assert.That(generated.Questions[0].OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
        Assert.That(generated.Questions[0].Points, Is.EqualTo(3));
        Assert.That(client.UserPrompts[1], Does.Contain("\"mode\":\"numeric\""));
    }

    [Test]
    public async Task Generate_OpenTextPromptModeMismatch_SwitchesToProgramOutput()
    {
        var auditJson = FixedOpenTextAuditJson(
            1,
            "Что выведет программа? Запиши точный вывод программы.\n```python\ni = 1\nwhile i <= 4:\n    print(i)\n    i = i + 1\n```",
            "1\n2\n3\n4",
            """{ "mode": "program-output" }""");
        var client = new FakeLlmChatClient(LoopPrintQuizJson(), auditJson);
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Python loops", 1, QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(generated.Questions[0].Prompt, Does.Contain("точный вывод программы"));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("1\n2\n3\n4"));
        Assert.That(generated.Questions[0].OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.ProgramOutput));
        Assert.That(generated.Questions[0].Points, Is.EqualTo(3));
    }

    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"Запиши последнее число.","acceptedAnswer":"четыре","openTextRule":{"mode":"numeric"}}]}""",
        Description = "non-numeric answer for numeric mode")]
    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"Что напечатает программа?","acceptedAnswer":"один два три","openTextRule":{"mode":"text"}}]}""",
        Description = "more than two tokens for text mode")]
    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"Запиши последнее число.","acceptedAnswer":"4","choices":[{"text":"4"}]}]}""",
        Description = "choices on open-text")]
    public async Task Generate_InvalidOpenTextRewrite_KeepsOriginalQuestion(string auditJson)
    {
        var client = new FakeLlmChatClient(LoopPrintQuizJson(), auditJson);
        var service = new QuizGenerationService(client);

        var generated = await service.Generate(
            Request("Python loops", 1, QuizGenerationQuestionTypes.OpenText),
            Settings);

        Assert.That(generated.Questions[0].Prompt, Does.Contain("Запиши ответ числом"));
        Assert.That(generated.Questions[0].AcceptedAnswer, Is.EqualTo("4"));
        Assert.That(generated.Questions[0].OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_OpenTextOmittedRule_PreservesOriginalModeOnRewrite()
    {
        const string code = "```python\ni = 1\nwhile i <= 4:\n    print(i)\n    i = i + 1\n```";
        var numeric = await new QuizGenerationService(new FakeLlmChatClient(
                LoopPrintQuizJson(),
                FixedOpenTextAuditJson(1, $"Что выведет программа? Запиши последнее напечатанное число.\n{code}", "4")))
            .Generate(Request("Python loops", 1, QuizGenerationQuestionTypes.OpenText), Settings);
        Assert.That(numeric.Questions[0].AcceptedAnswer, Is.EqualTo("4"));
        Assert.That(numeric.Questions[0].OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));

        const string outputQuizJson = """
            { "title": "Loops", "questions": [{ "prompt": "Что выведет программа?\n```python\ni = 1\nwhile i <= 2:\n    print(i)\n    i = i + 1\n```", "type": "open-text", "openTextRule": { "mode": "program-output" }, "acceptedAnswer": "1\n2", "points": 2 }] }
            """;
        var output = await new QuizGenerationService(new FakeLlmChatClient(
                outputQuizJson,
                FixedOpenTextAuditJson(1, $"Что выведет программа? Запиши точный вывод программы.\n{code}", "1\n2\n3\n4")))
            .Generate(Request("Python loops", 1, QuizGenerationQuestionTypes.OpenText), Settings);
        Assert.That(output.Questions[0].Prompt, Does.Contain("точный вывод программы"));
        Assert.That(output.Questions[0].AcceptedAnswer, Is.EqualTo("1\n2\n3\n4"));
        Assert.That(output.Questions[0].OpenTextRule!.Mode, Is.EqualTo(OpenTextMode.ProgramOutput));
    }

    [Test]
    public async Task Generate_OpenTextOmittedRuleWithChangedAnswer_DropsStaleExtrasButKeepsThemWhenAnswerUnchanged()
    {
        const string quizJson = """
            { "title": "Logic", "questions": [{ "prompt": "Что вернёт `1 > 2`?", "type": "open-text", "openTextRule": { "mode": "text", "additionalAcceptedAnswers": ["Ложь"] }, "acceptedAnswer": "False", "points": 2 }] }
            """;
        var changed = await new QuizGenerationService(new FakeLlmChatClient(
                quizJson,
                FixedOpenTextAuditJson(1, "Что вернёт `2 > 1`?", "True")))
            .Generate(Request("Logic", 1, QuizGenerationQuestionTypes.OpenText), Settings);
        Assert.That(changed.Questions[0].AcceptedAnswer, Is.EqualTo("True"));
        Assert.That(changed.Questions[0].OpenTextRule, Is.Null);

        var unchanged = await new QuizGenerationService(new FakeLlmChatClient(
                quizJson,
                FixedOpenTextAuditJson(1, "Какое значение имеет `1 > 2`?", "False")))
            .Generate(Request("Logic", 1, QuizGenerationQuestionTypes.OpenText), Settings);
        Assert.That(unchanged.Questions[0].OpenTextRule!.AdditionalAcceptedAnswers, Is.EqualTo((string[])["Ложь"]));
    }

    [Test]
    public async Task Generate_SingleChoiceWrongFlag_FixesCorrectChoicePreservingPoints()
    {
        const string quizJson = """
            {
              "title": "Fractions",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "points": 2,
                  "choices": [{ "text": "2/4", "isCorrect": false }, { "text": "1/3", "isCorrect": true }, { "text": "2/3", "isCorrect": false }]
                }
              ]
            }
            """;
        const string auditJson = """
            {
              "results": [
                {
                  "number": 1,
                  "ok": false,
                  "reason": "Only 2/4 equals one half.",
                  "prompt": "Which equals one half?",
                  "choices": [{ "text": "2/4", "isCorrect": true }, { "text": "1/3", "isCorrect": false }, { "text": "2/3", "isCorrect": false }]
                }
              ]
            }
            """;
        var generated = await new QuizGenerationService(new FakeLlmChatClient(quizJson, auditJson))
            .Generate(Request("Fractions", 1, QuizGenerationQuestionTypes.SingleChoice), Settings);

        Assert.That(
            generated.Questions[0].Choices.Single(choice => choice.IsCorrect).Text,
            Is.EqualTo("2/4"));
        Assert.That(generated.Questions[0].Points, Is.EqualTo(2));
    }

    [Test]
    public async Task Generate_MultipleChoiceWrongFlags_FixesCorrectChoicesPreservingPoints()
    {
        const string quizJson = """
            {
              "title": "Numbers",
              "questions": [
                {
                  "prompt": "Select even numbers.",
                  "type": "multiple-choice",
                  "points": 3,
                  "choices": [{ "text": "3", "isCorrect": true }, { "text": "4", "isCorrect": false }, { "text": "5", "isCorrect": false }]
                }
              ]
            }
            """;
        const string auditJson = """
            {
              "results": [
                {
                  "number": 1,
                  "ok": false,
                  "reason": "3 and 5 are odd; 4 and 6 are even.",
                  "prompt": "Select even numbers.",
                  "choices": [{ "text": "3", "isCorrect": false }, { "text": "4", "isCorrect": true }, { "text": "5", "isCorrect": false }, { "text": "6", "isCorrect": true }]
                }
              ]
            }
            """;
        var generated = await new QuizGenerationService(new FakeLlmChatClient(quizJson, auditJson))
            .Generate(Request("Numbers", 1, QuizGenerationQuestionTypes.MultipleChoice), Settings);

        Assert.That(
            generated.Questions[0].Choices.Where(choice => choice.IsCorrect).Select(choice => choice.Text),
            Is.EqualTo((string[])["4", "6"]));
        Assert.That(generated.Questions[0].Points, Is.EqualTo(3));
    }

    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"Which equals one half?","choices":[{"text":"2/4","isCorrect":true},{"text":"1/3","isCorrect":true},{"text":"2/3","isCorrect":false}]}]}""",
        Description = "two correct on single-choice")]
    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"Which equals one half?","choices":[{"text":"2/4","isCorrect":true},{"text":"2/4","isCorrect":false},{"text":"2/3","isCorrect":false}]}]}""",
        Description = "duplicate choice text")]
    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"Which equals one half?","choices":[{"text":"2/4","isCorrect":true},{"text":"1/3","isCorrect":false}]}]}""",
        Description = "fewer than three choices")]
    [TestCase("""{"results":[{"number":1,"ok":false,"prompt":"Which equals one half?","choices":[{"text":"2/4","isCorrect":false},{"text":"1/3","isCorrect":false},{"text":"2/3","isCorrect":false}]}]}""", Description = "zero correct on single-choice")]
    public async Task Generate_InvalidChoiceRewrite_KeepsOriginalQuestion(string auditJson)
    {
        var generated = await new QuizGenerationService(new FakeLlmChatClient(SingleChoiceJson(), auditJson))
            .Generate(Request("Fractions", 1, QuizGenerationQuestionTypes.SingleChoice), Settings);

        Assert.That(
            generated.Questions[0].Choices.Single(choice => choice.IsCorrect).Text,
            Is.EqualTo("2/4"));
        Assert.That(generated.Questions[0].Choices, Has.Count.EqualTo(4));
    }

    [Test]
    public async Task Generate_MatchingWrongPairs_FixesPairsPreservingPoints()
    {
        const string auditJson = """
            { "results": [{ "number": 1, "ok": false, "reason": "The first two meanings are swapped.", "prompt": "Match each term to its meaning.", "choices": [{ "text": "photosynthesis", "match": "plants make food from light" }, { "text": "respiration", "match": "cells release energy" }, { "text": "transpiration", "match": "water leaves the plant" }] }] }
            """;
        var generated = await new QuizGenerationService(new FakeLlmChatClient(MatchingQuizJson(), auditJson))
            .Generate(Request("Plants", 1, QuizGenerationQuestionTypes.Matching), Settings);

        Assert.That(generated.Questions[0].Choices.Select(choice => choice.Match), Is.EqualTo((string[])["plants make food from light", "cells release energy", "water leaves the plant"]));
        Assert.That(generated.Questions[0].Points, Is.EqualTo(2));
    }

    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"Match each term.","choices":[{"text":"layer","match":"one stack of pixels"},{"text":"layer","match":"a sheet in the file"},{"text":"selection","match":"the part tools affect"}]}]}""",
        Description = "duplicate terms")]
    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"Match each term.","choices":[{"text":"layer","match":"one stack of pixels"},{"text":"selection","match":"the part tools affect"}]}]}""",
        Description = "fewer than three pairs")]
    [TestCase("""{"results":[{"number":1,"ok":false,"prompt":"Match each term.","choices":[{"text":"layer","match":"one stack of pixels"},{"text":"background","match":"One stack of pixels"},{"text":"selection","match":"the part tools affect"}]}]}""", Description = "duplicate meanings")]
    [TestCase(
        """{"results":[{"number":1,"ok":false,"prompt":"Match each term.","choices":[{"text":"layer"},{"text":"selection"},{"text":"background"}]}]}""",
        Description = "choices omit match")]
    public async Task Generate_InvalidMatchingRewrite_KeepsOriginalQuestion(string auditJson)
    {
        var generated = await new QuizGenerationService(new FakeLlmChatClient(MatchingQuizJson(), auditJson))
            .Generate(Request("Plants", 1, QuizGenerationQuestionTypes.Matching), Settings);

        Assert.That(generated.Questions[0].Choices.Select(choice => choice.Match), Is.EqualTo((string[])["cells release energy", "plants make food from light", "water leaves the plant"]));
    }

    private static string LoopPrintQuizJson() =>
        """
        { "title": "Loops", "questions": [{ "prompt": "Что выведет программа? Запиши ответ числом.\n```python\ni = 1\nwhile i <= 4:\n    print(i)\n    i = i + 1\n```", "type": "open-text", "openTextRule": { "mode": "numeric" }, "acceptedAnswer": "4", "points": 3 }] }
        """;

    private static string MatchingQuizJson() =>
        """
        { "title": "Terms", "questions": [{ "prompt": "Match each term to its meaning.", "type": "matching", "points": 2, "choices": [{ "text": "photosynthesis", "match": "cells release energy", "isCorrect": true }, { "text": "respiration", "match": "plants make food from light" }, { "text": "transpiration", "match": "water leaves the plant", "isCorrect": true }] }] }
        """;
}
