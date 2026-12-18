using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Infrastructure.Llm;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class OpenAiCompatibleChatClientReasoningTests
{
    private static readonly LlmSettings Settings = new("https://api.example.test/v1", "test-key", "test-model");
    private const string ReasoningRejectedJson =
        """{"error":{"message":"Unknown parameter: 'reasoning_effort'","type":"invalid_request_error"}}""";
    private const string ResponseFormatRejectedJson =
        """{"error":{"message":"Parameter 'response_format' is not supported","type":"invalid_request_error"}}""";

    [Test]
    public async Task CompleteJsonAsync_DefaultsToNoneReasoningEffortInRequestBody()
    {
        var handler = new QueueHttpHandler(
            (HttpStatusCode.OK, ChatCompletionJson("""{"title":"T"}""")));
        var client = CreateClient(handler);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings);

        Assert.That(content, Does.Contain("\"title\""));
        Assert.That(handler.Bodies, Has.Count.EqualTo(1));
        Assert.That(
            Root(handler.Bodies[0]).GetProperty("reasoning_effort").GetString(),
            Is.EqualTo("none"));
    }

    [Test]
    public async Task CompleteJsonAsync_WhenLowReasoningEffortRequested_SendsLowInRequestBody()
    {
        var handler = new QueueHttpHandler(
            (HttpStatusCode.OK, ChatCompletionJson("""{"title":"T"}""")));
        var client = CreateClient(handler);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings,
            new LlmChatCallOptions(ReasoningEffort: LlmReasoningEffort.Low));

        Assert.That(content, Does.Contain("\"title\""));
        Assert.That(handler.Bodies, Has.Count.EqualTo(1));
        Assert.That(
            Root(handler.Bodies[0]).GetProperty("reasoning_effort").GetString(),
            Is.EqualTo("low"));
    }

    [Test]
    public async Task CompleteJsonAsync_WhenProviderRejectsReasoningEffort_RetriesKeepingJsonObject()
    {
        var handler = new QueueHttpHandler(
            (HttpStatusCode.BadRequest, ReasoningRejectedJson),
            (HttpStatusCode.OK, ChatCompletionJson("""{"title":"T"}""")));
        var client = CreateClient(handler);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings);

        Assert.That(content, Does.Contain("\"title\""));
        Assert.That(handler.Bodies, Has.Count.EqualTo(2));
        Assert.That(
            Root(handler.Bodies[0]).GetProperty("reasoning_effort").GetString(),
            Is.EqualTo("none"));
        Assert.That(Root(handler.Bodies[1]).TryGetProperty("reasoning_effort", out _), Is.False);
        Assert.That(
            Root(handler.Bodies[1]).GetProperty("response_format").GetProperty("type").GetString(),
            Is.EqualTo("json_object"));
    }

    [Test]
    public async Task CompleteJsonAsync_WhenProviderRejectsResponseFormat_RetriesKeepingReasoningEffort()
    {
        var handler = new QueueHttpHandler(
            (HttpStatusCode.BadRequest, ResponseFormatRejectedJson),
            (HttpStatusCode.OK, ChatCompletionJson("""{"title":"T"}""")));
        var client = CreateClient(handler);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings);

        Assert.That(content, Does.Contain("\"title\""));
        Assert.That(handler.Bodies, Has.Count.EqualTo(2));
        Assert.That(
            Root(handler.Bodies[0]).GetProperty("response_format").GetProperty("type").GetString(),
            Is.EqualTo("json_object"));
        Assert.That(Root(handler.Bodies[1]).TryGetProperty("response_format", out _), Is.False);
        Assert.That(
            Root(handler.Bodies[1]).GetProperty("reasoning_effort").GetString(),
            Is.EqualTo("none"));
    }

    [Test]
    public async Task CompleteJsonAsync_WhenProviderRejectsReasoningEffortThenResponseFormat_RetriesBothSequentially()
    {
        var handler = new QueueHttpHandler(
            (HttpStatusCode.BadRequest, ReasoningRejectedJson),
            (HttpStatusCode.BadRequest, ResponseFormatRejectedJson),
            (HttpStatusCode.OK, ChatCompletionJson("""{"title":"T"}""")));
        var client = CreateClient(handler);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings);

        Assert.That(content, Does.Contain("\"title\""));
        Assert.That(handler.Bodies, Has.Count.EqualTo(3));
        Assert.That(Root(handler.Bodies[2]).TryGetProperty("reasoning_effort", out _), Is.False);
        Assert.That(Root(handler.Bodies[2]).TryGetProperty("response_format", out _), Is.False);
    }

    [Test]
    public async Task CompleteJsonAsync_MultiTurnToolCallAfterReasoningEffortFallback_OmitsReasoningEffortOnToolTurns()
    {
        var handler = new QueueHttpHandler(
            (HttpStatusCode.BadRequest, ReasoningRejectedJson),
            (HttpStatusCode.OK, ToolCallsJson("list_files", "{}")),
            (HttpStatusCode.OK, ChatCompletionJson("""{"title":"T"}""")));
        var client = CreateClient(handler);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings,
            new LlmChatCallOptions(Tools: new FakeToolSession()));

        Assert.That(content, Does.Contain("\"title\""));
        Assert.That(handler.Bodies, Has.Count.EqualTo(3));
        Assert.That(
            Root(handler.Bodies[0]).GetProperty("reasoning_effort").GetString(),
            Is.EqualTo("none"));
        Assert.That(Root(handler.Bodies[2]).TryGetProperty("reasoning_effort", out _), Is.False);
        Assert.That(Root(handler.Bodies[2]).TryGetProperty("response_format", out _), Is.False);
    }

    [Test]
    public async Task CompleteJsonAsync_MultiTurnToolCallAfterReasoningEffortFallback_KeepsJsonObjectOnFinalWriteTurn()
    {
        var handler = new QueueHttpHandler(
            (HttpStatusCode.BadRequest, ReasoningRejectedJson),
            (HttpStatusCode.OK, ToolCallsJson("list_files", "{}")),
            (HttpStatusCode.OK, ChatCompletionJson("Here is a summary before JSON.")),
            (HttpStatusCode.OK, ChatCompletionJson("""{"title":"T"}""")));
        var client = CreateClient(handler);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings,
            new LlmChatCallOptions(Tools: new FakeToolSession()));

        Assert.That(content, Does.Contain("\"title\""));
        Assert.That(handler.Bodies, Has.Count.EqualTo(4));
        Assert.That(Root(handler.Bodies[3]).TryGetProperty("reasoning_effort", out _), Is.False);
        Assert.That(
            Root(handler.Bodies[3]).GetProperty("response_format").GetProperty("type").GetString(),
            Is.EqualTo("json_object"));
    }

    private static OpenAiCompatibleChatClient CreateClient(QueueHttpHandler handler)
    {
        var httpClient = new HttpClient(handler);
        var transport = new HttpClientPipelineTransport(httpClient);
        return new OpenAiCompatibleChatClient(NullLlmRequestLog.Instance, transport);
    }

    private static JsonElement Root(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    private static string ChatCompletionJson(string content)
    {
        var message = new JsonObject
        {
            ["role"] = "assistant",
            ["content"] = content
        };
        var choice = new JsonObject
        {
            ["index"] = 0,
            ["message"] = message,
            ["finish_reason"] = "stop"
        };
        return CompletionRoot(new JsonArray(choice)).ToJsonString();
    }

    private static string ToolCallsJson(string name, string arguments)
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
        return CompletionRoot(new JsonArray(choice)).ToJsonString();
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

    private sealed class QueueHttpHandler(params (HttpStatusCode Status, string Body)[] responses) : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode Status, string Body)> _responses = new(responses);

        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Bodies.Add(request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken));
            if (_responses.Count == 0)
            {
                Assert.Fail("Unexpected extra HTTP request.");
            }

            var (status, body) = _responses.Dequeue();
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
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
