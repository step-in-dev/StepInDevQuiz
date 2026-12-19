using System.ClientModel.Primitives;
using System.Text.Json.Nodes;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Infrastructure.Llm;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class OpenAiCompatibleChatClientUsageTests
{
    private static readonly LlmSettings Settings = new("https://api.example.test/v1", "test-key", "test-model");

    [Test]
    public async Task CompleteJsonAsync_DeepSeekUsageFields_LogsCacheHitMissReasoningAndDuration()
    {
        var usageJson = """
            {
              "prompt_tokens": 1000,
              "prompt_cache_hit_tokens": 640,
              "prompt_cache_miss_tokens": 360,
              "completion_tokens": 120,
              "total_tokens": 1120,
              "completion_tokens_details": { "reasoning_tokens": 32 }
            }
            """;
        var handler = new QueueHttpHandler(
            ChatCompletionJson(
                """{"title":"T"}""",
                "stop",
                usageJson,
                reasoningContent: "reasoning text here"));
        var log = new RecordingRequestLog();
        var client = CreateClient(handler, log);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings);

        Assert.That(content, Does.Contain("\"title\""));
        var usage = SingleLoggedUsage(log);
        Assert.That(usage, Is.Not.Null);
        Assert.That(usage!.InputTokens, Is.EqualTo(1000));
        Assert.That(usage.OutputTokens, Is.EqualTo(120));
        Assert.That(usage.TotalTokens, Is.EqualTo(1120));
        Assert.That(usage.CachedInputTokens, Is.EqualTo(640));
        Assert.That(usage.UncachedInputTokens, Is.EqualTo(360));
        Assert.That(usage.ReasoningTokens, Is.EqualTo(32));
        Assert.That(usage.ReasoningChars, Is.EqualTo("reasoning text here".Length));
        Assert.That(usage.FinishReason, Is.EqualTo("stop"));
        Assert.That(usage.DurationMs, Is.Not.Null.And.GreaterThanOrEqualTo(0));
    }

    [Test]
    public async Task CompleteJsonAsync_OpenAiUsageDetails_LogsCachedDerivedUncachedAndReasoning()
    {
        var usageJson = """
            {
              "prompt_tokens": 500,
              "completion_tokens": 50,
              "total_tokens": 550,
              "prompt_tokens_details": { "cached_tokens": 200 },
              "completion_tokens_details": { "reasoning_tokens": 10 }
            }
            """;
        var handler = new QueueHttpHandler(ChatCompletionJson("""{"title":"T"}""", "stop", usageJson));
        var log = new RecordingRequestLog();
        var client = CreateClient(handler, log);

        await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings);

        var usage = SingleLoggedUsage(log);
        Assert.That(usage, Is.Not.Null);
        Assert.That(usage!.InputTokens, Is.EqualTo(500));
        Assert.That(usage.OutputTokens, Is.EqualTo(50));
        Assert.That(usage.TotalTokens, Is.EqualTo(550));
        Assert.That(usage.CachedInputTokens, Is.EqualTo(200));
        Assert.That(usage.UncachedInputTokens, Is.EqualTo(300));
        Assert.That(usage.ReasoningTokens, Is.EqualTo(10));
        Assert.That(usage.FinishReason, Is.EqualTo("stop"));
        Assert.That(usage.DurationMs, Is.Not.Null.And.GreaterThanOrEqualTo(0));
    }

    [Test]
    public async Task CompleteJsonAsync_NullOptionalUsageFields_LogsCoreTokensWithoutThrowing()
    {
        var usageJson = """
            {
              "prompt_tokens": 1000,
              "prompt_cache_hit_tokens": null,
              "prompt_cache_miss_tokens": null,
              "completion_tokens": 120,
              "total_tokens": 1120,
              "prompt_tokens_details": { "cached_tokens": null },
              "completion_tokens_details": { "reasoning_tokens": null }
            }
            """;
        var handler = new QueueHttpHandler(ChatCompletionJson("""{"title":"T"}""", "stop", usageJson));
        var log = new RecordingRequestLog();
        var client = CreateClient(handler, log);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings);

        Assert.That(content, Does.Contain("\"title\""));
        var usage = SingleLoggedUsage(log);
        Assert.That(usage, Is.Not.Null);
        Assert.That(usage!.InputTokens, Is.EqualTo(1000));
        Assert.That(usage.OutputTokens, Is.EqualTo(120));
        Assert.That(usage.TotalTokens, Is.EqualTo(1120));
        // Null detail fields fall back to the SDK's zero-valued details objects.
        Assert.That(usage.CachedInputTokens, Is.EqualTo(0));
        Assert.That(usage.UncachedInputTokens, Is.EqualTo(1000));
        Assert.That(usage.ReasoningTokens, Is.EqualTo(0));
        Assert.That(usage.FinishReason, Is.EqualTo("stop"));
        Assert.That(usage.DurationMs, Is.Not.Null.And.GreaterThanOrEqualTo(0));
    }

    [Test]
    public async Task CompleteJsonAsync_NoUsageInResponse_LogsNullUsage()
    {
        var handler = new QueueHttpHandler(ChatCompletionJson("""{"title":"T"}""", "stop", usageJson: null));
        var log = new RecordingRequestLog();
        var client = CreateClient(handler, log);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings);

        Assert.That(content, Does.Contain("\"title\""));
        Assert.That(SingleLoggedUsage(log), Is.Null);
    }

    [Test]
    public async Task CompleteJsonAsync_MultiTurnToolCall_LogsUsageForEachTurn()
    {
        var firstUsageJson = """
            {
              "prompt_tokens": 100,
              "prompt_cache_hit_tokens": 40,
              "prompt_cache_miss_tokens": 60,
              "completion_tokens": 10,
              "total_tokens": 110,
              "completion_tokens_details": { "reasoning_tokens": 5 }
            }
            """;
        var secondUsageJson = """
            {
              "prompt_tokens": 200,
              "prompt_cache_hit_tokens": 150,
              "prompt_cache_miss_tokens": 50,
              "completion_tokens": 20,
              "total_tokens": 220,
              "completion_tokens_details": { "reasoning_tokens": 7 }
            }
            """;
        var handler = new QueueHttpHandler(
            ToolCallsJson("list_files", "{}", firstUsageJson),
            ChatCompletionJson("""{"title":"T"}""", "stop", secondUsageJson));
        var log = new RecordingRequestLog();
        var client = CreateClient(handler, log);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes.",
            "Topic: fractions",
            Settings,
            new LlmChatCallOptions(Tools: new FakeToolSession()));

        Assert.That(content, Does.Contain("\"title\""));
        var usages = LoggedEntries(log).Select(entry => entry.Usage).ToArray();
        Assert.That(usages, Has.Length.EqualTo(2));
        var firstUsage = usages[0];
        Assert.That(firstUsage, Is.Not.Null);
        Assert.That(firstUsage!.InputTokens, Is.EqualTo(100));
        Assert.That(firstUsage.CachedInputTokens, Is.EqualTo(40));
        Assert.That(firstUsage.UncachedInputTokens, Is.EqualTo(60));
        Assert.That(firstUsage.ReasoningTokens, Is.EqualTo(5));
        Assert.That(firstUsage.FinishReason, Is.EqualTo("tool_calls"));
        var secondUsage = usages[1];
        Assert.That(secondUsage, Is.Not.Null);
        Assert.That(secondUsage!.InputTokens, Is.EqualTo(200));
        Assert.That(secondUsage.CachedInputTokens, Is.EqualTo(150));
        Assert.That(secondUsage.UncachedInputTokens, Is.EqualTo(50));
        Assert.That(secondUsage.ReasoningTokens, Is.EqualTo(7));
        Assert.That(secondUsage.FinishReason, Is.EqualTo("stop"));
    }

    [Test]
    public void CompleteJsonAsync_LengthFinishReason_LogsUsageBeforeThrowing()
    {
        var usageJson = """
            {
              "prompt_tokens": 300,
              "completion_tokens": 999,
              "total_tokens": 1299
            }
            """;
        var handler = new QueueHttpHandler(ChatCompletionJson("""{"title":"T","questions":[""", "length", usageJson));
        var log = new RecordingRequestLog();
        var client = CreateClient(handler, log);

        Assert.ThrowsAsync<QuizGenerationException>(async () => await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings));

        var usage = SingleLoggedUsage(log);
        Assert.That(usage, Is.Not.Null);
        Assert.That(usage!.InputTokens, Is.EqualTo(300));
        Assert.That(usage.OutputTokens, Is.EqualTo(999));
        Assert.That(usage.TotalTokens, Is.EqualTo(1299));
        Assert.That(usage.FinishReason, Is.EqualTo("length"));
    }

    [Test]
    public void CompleteJsonAsync_EmptyContentWithReasoningContent_LogsReasoningAndThrowsEmptyResponse()
    {
        const string reasoning = "The JSON object should list each audited question.";
        var handler = new QueueHttpHandler(
            ChatCompletionJson("", "stop", usageJson: null, reasoningContent: reasoning));
        var log = new RecordingRequestLog();
        var client = CreateClient(handler, log);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(async () => await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings));

        Assert.That(ex!.IsEmptyResponse, Is.True);
        Assert.That(ex.Message, Is.EqualTo(QuizGenerationException.EmptyResponseMessage));
        var response = SingleLoggedResponse(log);
        Assert.That(response, Does.Contain("(empty content)"));
        Assert.That(response, Does.Contain("--- reasoning_content ---"));
        Assert.That(response, Does.Contain(reasoning));
    }

    [Test]
    public void CompleteJsonAsync_WhitespaceContentWithReasoning_LogsWhitespaceLengthAndReasoning()
    {
        const string reasoning = "Thinking in the generic reasoning field.";
        const string usageJson = """
            {
              "prompt_tokens": 10,
              "completion_tokens": 20,
              "total_tokens": 30
            }
            """;
        var handler = new QueueHttpHandler(
            ChatCompletionJson("    ", "stop", usageJson, reasoning: reasoning));
        var log = new RecordingRequestLog();
        var client = CreateClient(handler, log);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(async () => await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings));

        Assert.That(ex!.IsEmptyResponse, Is.True);
        var response = SingleLoggedResponse(log);
        Assert.That(response, Does.Contain("(whitespace-only content: 4 chars)"));
        Assert.That(response, Does.Contain("--- reasoning_content ---"));
        Assert.That(response, Does.Contain(reasoning));
        Assert.That(SingleLoggedUsage(log)!.ReasoningChars, Is.EqualTo(reasoning.Length));
    }

    [Test]
    public void CompleteJsonAsync_EmptyContentWithoutReasoning_LogsEmptyMarkerOnly()
    {
        var handler = new QueueHttpHandler(ChatCompletionJson("", "stop", usageJson: null));
        var log = new RecordingRequestLog();
        var client = CreateClient(handler, log);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(async () => await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings));

        Assert.That(ex!.IsEmptyResponse, Is.True);
        var response = SingleLoggedResponse(log);
        Assert.That(response, Is.EqualTo("(empty content)"));
        Assert.That(response, Does.Not.Contain("--- reasoning_content ---"));
    }

    [Test]
    public void CompleteJsonAsync_WhitespaceReasoningContent_FallsBackToReasoningField()
    {
        const string reasoning = "Fallback reasoning channel text.";
        const string usageJson = """
            {
              "prompt_tokens": 10,
              "completion_tokens": 20,
              "total_tokens": 30
            }
            """;
        var handler = new QueueHttpHandler(
            ChatCompletionJson("", "stop", usageJson, reasoningContent: "  ", reasoning: reasoning));
        var log = new RecordingRequestLog();
        var client = CreateClient(handler, log);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(async () => await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings));

        Assert.That(ex!.IsEmptyResponse, Is.True);
        var response = SingleLoggedResponse(log);
        Assert.That(response, Does.Contain("(empty content)"));
        Assert.That(response, Does.Contain("--- reasoning_content ---"));
        Assert.That(response, Does.Contain(reasoning));
        Assert.That(SingleLoggedUsage(log)!.ReasoningChars, Is.EqualTo(reasoning.Length));
    }

    [Test]
    public async Task CompleteJsonAsync_NonEmptyContentWithReasoningContent_DoesNotDumpReasoningInResponseBody()
    {
        const string reasoning = "This thinking must not appear in a normal turn.";
        const string usageJson = """
            {
              "prompt_tokens": 10,
              "completion_tokens": 20,
              "total_tokens": 30
            }
            """;
        var handler = new QueueHttpHandler(
            ChatCompletionJson("""{"title":"T"}""", "stop", usageJson, reasoningContent: reasoning));
        var log = new RecordingRequestLog();
        var client = CreateClient(handler, log);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings);

        Assert.That(content, Is.EqualTo("""{"title":"T"}"""));
        var response = SingleLoggedResponse(log);
        Assert.That(response, Is.EqualTo("""{"title":"T"}"""));
        Assert.That(response, Does.Not.Contain("(empty content)"));
        Assert.That(response, Does.Not.Contain("--- reasoning_content ---"));
        Assert.That(response, Does.Not.Contain(reasoning));
        Assert.That(SingleLoggedUsage(log)!.ReasoningChars, Is.EqualTo(reasoning.Length));
    }

    private static OpenAiCompatibleChatClient CreateClient(HttpMessageHandler handler, RecordingRequestLog log)
    {
        var httpClient = new HttpClient(handler);
        var transport = new HttpClientPipelineTransport(httpClient);
        return new OpenAiCompatibleChatClient(log, transport);
    }

    private static LlmTurnUsage? SingleLoggedUsage(RecordingRequestLog log)
    {
        var entries = LoggedEntries(log);
        Assert.That(entries, Has.Length.EqualTo(1));
        return entries[0].Usage;
    }

    private static string SingleLoggedResponse(RecordingRequestLog log)
    {
        var entries = LoggedEntries(log);
        Assert.That(entries, Has.Length.EqualTo(1));
        Assert.That(entries[0].Response, Is.Not.Null);
        return entries[0].Response!;
    }

    private static RecordedTurn[] LoggedEntries(RecordingRequestLog log) =>
        log.Turns.Where(entry => entry.Response is not null).ToArray();

    private static string ChatCompletionJson(
        string content,
        string finishReason,
        string? usageJson,
        string? reasoningContent = null,
        string? reasoning = null)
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

        if (reasoning is not null)
        {
            message["reasoning"] = reasoning;
        }

        var choice = new JsonObject
        {
            ["index"] = 0,
            ["message"] = message,
            ["finish_reason"] = finishReason
        };
        var root = CompletionRoot(new JsonArray(choice));
        AddUsage(root, usageJson);
        return root.ToJsonString();
    }

    private static string ToolCallsJson(string name, string arguments, string usageJson)
    {
        var toolCall = new JsonObject
        {
            ["id"] = "call_1",
            ["type"] = "function",
            ["function"] = new JsonObject
            {
                ["name"] = name,
                ["arguments"] = arguments
            }
        };
        var message = new JsonObject
        {
            ["role"] = "assistant",
            ["content"] = null,
            ["tool_calls"] = new JsonArray(toolCall)
        };
        var choice = new JsonObject
        {
            ["index"] = 0,
            ["message"] = message,
            ["finish_reason"] = "tool_calls"
        };
        var root = CompletionRoot(new JsonArray(choice));
        AddUsage(root, usageJson);
        return root.ToJsonString();
    }

    private static JsonObject CompletionRoot(JsonArray choices) =>
        new()
        {
            ["id"] = "chatcmpl-test",
            ["object"] = "chat.completion",
            ["created"] = 1,
            ["model"] = "test-model",
            ["choices"] = choices
        };

    private static void AddUsage(JsonObject root, string? usageJson)
    {
        if (usageJson is not null)
        {
            root["usage"] = JsonNode.Parse(usageJson);
        }
    }

    private sealed record RecordedTurn(int Turn, string? Response, LlmTurnUsage? Usage);

    private sealed class RecordingRequestLog : ILlmRequestLog
    {
        public string FilePath => string.Empty;

        public List<RecordedTurn> Turns { get; } = [];

        public ILlmRequestLogSession StartSession(
            string model,
            string baseUrl,
            IReadOnlyList<string> toolNames,
            string? label = null) =>
            new RecordingSession(Turns);

        private sealed class RecordingSession(List<RecordedTurn> turns) : ILlmRequestLogSession
        {
            public void RecordTurn(
                int turn,
                bool jsonObject,
                bool toolsEnabled,
                IReadOnlyList<LlmRequestLogMessage> messages,
                string? response = null,
                LlmTurnUsage? usage = null,
                LlmReasoningEffort? reasoningEffort = null) =>
                turns.Add(new RecordedTurn(turn, response, usage));

            public void Dispose()
            {
            }
        }
    }

    private sealed class FakeToolSession : ILlmToolSession
    {
        public IReadOnlyList<LlmToolDefinition> Tools { get; } =
        [
            new(
                "list_files",
                "List text files",
                """{"type":"object","properties":{}}""")
        ];

        public Task<string> ExecuteAsync(
            string name,
            string argumentsJson,
            CancellationToken cancellationToken) =>
            Task.FromResult("notes.md");
    }
}
