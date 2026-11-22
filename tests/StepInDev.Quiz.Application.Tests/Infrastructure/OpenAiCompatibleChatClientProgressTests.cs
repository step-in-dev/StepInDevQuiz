using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Infrastructure.Llm;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class OpenAiCompatibleChatClientProgressTests
{
    private static readonly LlmSettings Settings = new("https://api.example.test/v1", "test-key", "test-model");
    private static readonly string[] WritingOnly = [LlmGenerationStatuses.WritingQuestions];
    private static readonly string[] StudyThenFindings =
    [
        LlmGenerationStatuses.StudyingTask,
        LlmGenerationStatuses.StudyingFindings
    ];
    private static readonly string[] StudyToolFindings =
    [
        LlmGenerationStatuses.StudyingTask,
        "Вызов list_files",
        LlmGenerationStatuses.StudyingFindings
    ];
    private static readonly string[] StudyThenWriting =
    [
        LlmGenerationStatuses.StudyingTask,
        LlmGenerationStatuses.WritingQuestions
    ];

    [Test]
    public async Task CompleteJsonAsync_WithoutTools_ReportsWritingStatus()
    {
        var handler = new QueueHttpHandler(
            ChatCompletionJson("""{"title":"T","questions":[{"prompt":"P","type":"open-text","acceptedAnswer":"1"}]}"""));
        var reported = new List<LlmToolActivity>();
        var client = CreateClient(handler);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings,
            tools: null,
            progress: new CollectingProgress(reported));

        Assert.That(content, Does.Contain("\"title\""));
        Assert.That(
            reported.Select(item => item.DisplayText),
            Is.EqualTo(WritingOnly));
        Assert.That(handler.RequestCount, Is.EqualTo(1));
    }

    [Test]
    public async Task CompleteJsonAsync_WithoutTools_ReportsCustomWritingStatus()
    {
        var handler = new QueueHttpHandler(
            ChatCompletionJson("""{"title":"T","entries":[]}"""));
        var reported = new List<LlmToolActivity>();
        var client = CreateClient(handler);

        await client.CompleteJsonAsync(
            "You generate crossword words. Reply with a json object only.",
            "Topic: computers",
            Settings,
            tools: null,
            progress: new CollectingProgress(reported),
            writingStatus: LlmGenerationStatuses.WritingCrosswordWords);

        Assert.That(
            reported.Select(item => item.DisplayText),
            Is.EqualTo(new[] { LlmGenerationStatuses.WritingCrosswordWords }));
    }

    [Test]
    public async Task CompleteJsonAsync_WithToolRoundThenAnswer_ReportsStudyStatuses()
    {
        var handler = new QueueHttpHandler(
            ToolCallsJson("list_files", "{}"),
            ChatCompletionJson("""{"title":"T","questions":[{"prompt":"P","type":"open-text","acceptedAnswer":"1"}]}"""));
        var reported = new List<LlmToolActivity>();
        var tools = new FakeToolSession();
        var client = CreateClient(handler);

        var content = await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings,
            tools,
            progress: new CollectingProgress(reported));

        Assert.That(content, Does.Contain("\"title\""));
        Assert.That(tools.ExecuteCount, Is.EqualTo(1));
        Assert.That(
            reported.Select(item => item.DisplayText),
            Is.EqualTo(StudyThenFindings));
        Assert.That(handler.RequestCount, Is.EqualTo(2));
    }

    [Test]
    public async Task CompleteJsonAsync_WithReportingTools_InterleavesToolCallsAndStatuses()
    {
        var handler = new QueueHttpHandler(
            ToolCallsJson("list_files", "{}"),
            ChatCompletionJson("""{"title":"T","questions":[{"prompt":"P","type":"open-text","acceptedAnswer":"1"}]}"""));
        var reported = new List<LlmToolActivity>();
        var progress = new CollectingProgress(reported);
        var tools = new ReportingToolSession(new FakeToolSession(), progress);
        var client = CreateClient(handler);

        await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings,
            tools,
            progress);

        Assert.That(
            reported.Select(item => item.DisplayText),
            Is.EqualTo(StudyToolFindings));
    }

    [Test]
    public async Task CompleteJsonAsync_NonJsonThenForcedJson_ReportsWritingStatus()
    {
        var handler = new QueueHttpHandler(
            ChatCompletionJson("I am ready to write the quiz."),
            ChatCompletionJson("""{"title":"T","questions":[{"prompt":"P","type":"open-text","acceptedAnswer":"1"}]}"""));
        var reported = new List<LlmToolActivity>();
        var client = CreateClient(handler);

        await client.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings,
            tools: new FakeToolSession(),
            progress: new CollectingProgress(reported));

        Assert.That(
            reported.Select(item => item.DisplayText),
            Is.EqualTo(StudyThenWriting));
        Assert.That(handler.RequestCount, Is.EqualTo(2));
    }

    private static OpenAiCompatibleChatClient CreateClient(HttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler);
        var transport = new HttpClientPipelineTransport(httpClient);
        return new OpenAiCompatibleChatClient(NullLlmRequestLog.Instance, transport);
    }

    private static string ChatCompletionJson(string content) =>
        $$"""
        {
          "id": "chatcmpl-test",
          "object": "chat.completion",
          "created": 1,
          "model": "test-model",
          "choices": [
            {
              "index": 0,
              "message": {
                "role": "assistant",
                "content": {{System.Text.Json.JsonSerializer.Serialize(content)}}
              },
              "finish_reason": "stop"
            }
          ]
        }
        """;

    private static string ToolCallsJson(string name, string arguments) =>
        $$"""
        {
          "id": "chatcmpl-tools",
          "object": "chat.completion",
          "created": 1,
          "model": "test-model",
          "choices": [
            {
              "index": 0,
              "message": {
                "role": "assistant",
                "content": null,
                "tool_calls": [
                  {
                    "id": "call_1",
                    "type": "function",
                    "function": {
                      "name": "{{name}}",
                      "arguments": {{System.Text.Json.JsonSerializer.Serialize(arguments)}}
                    }
                  }
                ]
              },
              "finish_reason": "tool_calls"
            }
          ]
        }
        """;

    private sealed class QueueHttpHandler(params string[] bodies) : HttpMessageHandler
    {
        private readonly Queue<string> _bodies = new(bodies);

        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            if (_bodies.Count == 0)
            {
                Assert.Fail("Unexpected extra HTTP request.");
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_bodies.Dequeue(), Encoding.UTF8, "application/json")
            };
            return Task.FromResult(response);
        }
    }

    private sealed class FakeToolSession : ILlmToolSession
    {
        public int ExecuteCount { get; private set; }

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
            CancellationToken cancellationToken)
        {
            ExecuteCount++;
            return Task.FromResult("notes.md");
        }
    }

    private sealed class ReportingToolSession(ILlmToolSession inner, IProgress<LlmToolActivity> progress) : ILlmToolSession
    {
        public IReadOnlyList<LlmToolDefinition> Tools => inner.Tools;

        public Task<string> ExecuteAsync(
            string name,
            string argumentsJson,
            CancellationToken cancellationToken)
        {
            progress.Report(LlmToolActivity.FromCall(name, argumentsJson));
            return inner.ExecuteAsync(name, argumentsJson, cancellationToken);
        }
    }

    private sealed class CollectingProgress(List<LlmToolActivity> items) : IProgress<LlmToolActivity>
    {
        public void Report(LlmToolActivity value) => items.Add(value);
    }
}
