using System.ClientModel.Primitives;
using System.Text.Json.Nodes;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Infrastructure.Llm;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class LlmGenerationEmptyRetryTests
{
    [Test]
    public async Task Generate_WhenInitialCallThrowsEmptyResponse_RetriesOnceWithSameParameters()
    {
        using var folder = new TempDirectory();
        await File.WriteAllTextAsync(folder.File("notes.md"), "Equivalent fractions\n");
        var client = new FakeLlmChatClient(SingleChoiceJson(), OkAuditJson(1))
        {
            ExceptionOnCall = QuizGenerationException.EmptyResponse(),
            ExceptionAtCallNumbers = [1]
        };
        var reported = new List<LlmToolActivity>();

        var generated = await new QuizGenerationService(client).Generate(
            Request(
                "Fractions",
                1,
                QuizGenerationQuestionTypes.SingleChoice,
                [MaterialSelection.Folder(folder.Path)]),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
        Assert.That(client.CallCount, Is.EqualTo(3));
        Assert.That(client.ToolsPerCall[0], Is.Not.Null);
        Assert.That(client.ProgressPerCall[0], Is.Not.Null);
        AssertSameCall(client, 0, 1);
    }

    [Test]
    public void Generate_WhenInitialCallThrowsEmptyResponseTwice_ThrowsWithoutRepairOrThirdAttempt()
    {
        var client = new FakeLlmChatClient("unused")
        {
            ExceptionOnCall = QuizGenerationException.EmptyResponse(),
            ExceptionAtCallNumbers = [1, 2]
        };
        var reported = new List<LlmToolActivity>();

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizGenerationService(client).Generate(
                Request("Fractions", 1, QuizGenerationQuestionTypes.SingleChoice),
                Settings,
                toolProgress: new CollectingProgress(reported)));

        AssertEmptyResponse(ex);
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(reported.Select(activity => activity.DisplayText), Does.Not.Contain(LlmGenerationStatuses.Repairing));
    }

    [Test]
    public void Generate_WhenInitialCallThrowsNonEmptyQuizGenerationException_DoesNotRetry()
    {
        var client = new FakeLlmChatClient("unused")
        {
            ExceptionOnCall = new QuizGenerationException("Ответ модели оборвался до полного JSON."),
            ExceptionAtCallNumbers = [1]
        };

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizGenerationService(client).Generate(
                Request("Fractions", 1, QuizGenerationQuestionTypes.SingleChoice),
                Settings));

        Assert.That(ex!.IsEmptyResponse, Is.False);
        Assert.That(ex.Message, Is.EqualTo("Ответ модели оборвался до полного JSON."));
        Assert.That(client.CallCount, Is.EqualTo(1));
    }

    [Test]
    public async Task Generate_WhenRepairCallThrowsEmptyResponse_RetriesRepairOnceWithSameParameters()
    {
        var client = new FakeLlmChatClient("{ not json", SingleChoiceJson(), OkAuditJson(1))
        {
            ExceptionOnCall = QuizGenerationException.EmptyResponse(),
            ExceptionAtCallNumbers = [2]
        };
        var reported = new List<LlmToolActivity>();

        var generated = await new QuizGenerationService(client).Generate(
            Request("Fractions", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings,
            toolProgress: new CollectingProgress(reported));

        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
        Assert.That(client.CallCount, Is.EqualTo(4));
        AssertSameCall(client, 1, 2);
        Assert.That(client.ToolsPerCall[1], Is.Null);
        Assert.That(client.ToolsPerCall[2], Is.Null);
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(RepairThenCheckingQuestions));
    }

    [Test]
    public void Generate_WhenRepairCallThrowsEmptyResponseTwice_ThrowsWithoutThirdRepairAttempt()
    {
        var client = new FakeLlmChatClient("{ not json")
        {
            ExceptionOnCall = QuizGenerationException.EmptyResponse(),
            ExceptionAtCallNumbers = [2, 3]
        };

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizGenerationService(client).Generate(
                Request("Fractions", 1, QuizGenerationQuestionTypes.SingleChoice),
                Settings));

        AssertEmptyResponse(ex);
        Assert.That(client.CallCount, Is.EqualTo(3));
    }

    [Test]
    public void Generate_WhenCancelledDuringInitialCall_PropagatesWithoutRetrying()
    {
        using var cts = new CancellationTokenSource();
        var client = new FakeLlmChatClient(SingleChoiceJson())
        {
            BeforeCall = n =>
            {
                if (n == 1)
                {
                    cts.Cancel();
                }
            }
        };

        Assert.ThrowsAsync<OperationCanceledException>(() =>
            new QuizGenerationService(client).Generate(
                Request("Fractions", 1, QuizGenerationQuestionTypes.SingleChoice),
                Settings,
                cancellationToken: cts.Token));
        Assert.That(client.CallCount, Is.EqualTo(1));
    }

    [Test]
    public async Task CrosswordGenerateWords_WhenInitialCallThrowsEmptyResponse_RetriesOnceKeepingWritingStatus()
    {
        var client = new FakeLlmChatClient(TwoWordsJson())
        {
            ExceptionOnCall = QuizGenerationException.EmptyResponse(),
            ExceptionAtCallNumbers = [1]
        };

        var generated = await new CrosswordLlmService(client).GenerateWords(
            new CrosswordWordsGenerationRequest("Информатика", 2),
            Settings);

        Assert.That(generated.Title, Is.EqualTo("Компьютер"));
        Assert.That(generated.Entries, Has.Count.EqualTo(2));
        Assert.That(client.CallCount, Is.EqualTo(2));
        AssertSameCall(client, 0, 1);
        Assert.That(client.WritingStatusesPerCall[0], Is.EqualTo(LlmGenerationStatuses.WritingCrosswordWords));
        Assert.That(client.ReasoningEffortsPerCall[0], Is.EqualTo(LlmReasoningEffort.Medium));
    }

    [Test]
    public async Task Generate_EndToEndWithFileLlmRequestLog_PreservesEmptyAttemptReasoningAndLogsRetryResponse()
    {
        const string reasoning = "Drafting questions...";
        var path = Path.Combine(
            Path.GetTempPath(),
            "stepindev-quiz-tests",
            Guid.NewGuid().ToString("N"),
            "llm-requests.log");
        const string emptyAttemptUsage = """
            {
              "prompt_tokens": 555,
              "completion_tokens": 666,
              "total_tokens": 1221
            }
            """;
        var quizJson = SingleChoiceJson();
        var auditJson = OkAuditJson(1);
        var handler = new QueueHttpHandler(
            ChatCompletionJson("", reasoning, emptyAttemptUsage),
            ChatCompletionJson(quizJson),
            ChatCompletionJson(auditJson));
        var log = new FileLlmRequestLog(path);
        var client = new OpenAiCompatibleChatClient(log, new HttpClientPipelineTransport(new HttpClient(handler)));

        try
        {
            var generated = await new QuizGenerationService(client).Generate(
                Request("Fractions", 1, QuizGenerationQuestionTypes.SingleChoice),
                Settings);

            Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
            var sessions = (await File.ReadAllTextAsync(path)).Split("\n\n---\n\n");
            Assert.That(sessions, Has.Length.EqualTo(3));
            Assert.That(sessions[0], Does.Contain("(empty content)"));
            Assert.That(sessions[0], Does.Contain("--- reasoning_content ---"));
            Assert.That(sessions[0], Does.Contain(reasoning));
            Assert.That(sessions[0], Does.Contain("in=555"));
            Assert.That(sessions[0], Does.Contain("out=666"));
            Assert.That(sessions[1], Does.Contain(quizJson));
            Assert.That(sessions[1], Does.Contain("reasoning_effort: low"));
            Assert.That(sessions[1], Does.Not.Contain("(empty content)"));
            Assert.That(sessions[2], Does.Contain(auditJson));
        }
        finally
        {
            var directory = Path.GetDirectoryName(path);
            if (directory is not null && Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static void AssertEmptyResponse(QuizGenerationException? ex)
    {
        Assert.That(ex, Is.Not.Null);
        Assert.That(ex!.IsEmptyResponse, Is.True);
        Assert.That(ex.Message, Is.EqualTo(QuizGenerationException.EmptyResponseMessage));
    }

    private static void AssertSameCall(FakeLlmChatClient client, int first, int second)
    {
        Assert.That(client.SystemPrompts[first], Is.EqualTo(client.SystemPrompts[second]));
        Assert.That(client.UserPrompts[first], Is.EqualTo(client.UserPrompts[second]));
        Assert.That(client.ToolsPerCall[first], Is.EqualTo(client.ToolsPerCall[second]));
        Assert.That(client.ProgressPerCall[first], Is.EqualTo(client.ProgressPerCall[second]));
        Assert.That(client.ReasoningEffortsPerCall[first], Is.EqualTo(client.ReasoningEffortsPerCall[second]));
        Assert.That(client.WritingStatusesPerCall[first], Is.EqualTo(client.WritingStatusesPerCall[second]));
    }

    private static string TwoWordsJson() =>
        """
        {
          "title": "Компьютер",
          "entries": [
            { "word": "процессор", "clue": "главная микросхема компьютера" },
            { "word": "монитор", "clue": "устройство вывода изображения" }
          ]
        }
        """;

    private static string ChatCompletionJson(
        string content,
        string? reasoningContent = null,
        string? usageJson = null)
    {
        var message = new JsonObject
        {
            ["role"] = "assistant",
            ["content"] = content
        };
        if (reasoningContent is not null)
        {
            message["reasoning_content"] = reasoningContent;
        }

        var root = new JsonObject
        {
            ["id"] = "chatcmpl-test",
            ["object"] = "chat.completion",
            ["created"] = 1,
            ["model"] = "test-model",
            ["choices"] = new JsonArray(new JsonObject
            {
                ["index"] = 0,
                ["message"] = message,
                ["finish_reason"] = "stop"
            })
        };
        if (usageJson is not null)
        {
            root["usage"] = JsonNode.Parse(usageJson);
        }

        return root.ToJsonString();
    }
}
