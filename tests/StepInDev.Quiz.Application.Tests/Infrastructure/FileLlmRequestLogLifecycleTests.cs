using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Infrastructure.Llm;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class FileLlmRequestLogLifecycleTests
{
    private static readonly LlmSettings Settings = new("https://api.example.test/v1", "test-key", "test-model");

    [Test]
    public void StartSession_DisposedSession_FreezesPrefixWithoutRewritingItAndTruncatesShrinkingTail()
    {
        var path = CreateTempLogPath();
        var log = new FileLlmRequestLog(path);

        try
        {
            var first = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "First");
            first.RecordTurn(
                1,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "marker-alpha")],
                "first-response");
            first.Dispose();

            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
            Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(path).Length));

            OverwriteAsciiMarker(path, "marker-alpha", "MARKER-FIXED");

            var second = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Second");
            second.RecordTurn(
                1,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "long-payload-" + new string('x', 80))],
                "long-response-" + new string('y', 80));
            second.RecordTurn(
                2,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "short")],
                "ok");
            second.Dispose();

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("MARKER-FIXED"));
            Assert.That(text, Does.Not.Contain("marker-alpha"));
            Assert.That(text, Does.Contain("\n\n---\n\n"));
            Assert.That(text, Does.Contain("======== Turn 2 ========"));
            Assert.That(text, Does.Contain("short"));
            Assert.That(text, Does.Not.Contain("long-payload-"));
            Assert.That(text, Does.Not.Contain("long-response-"));
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
            Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(path).Length));
        }
        finally
        {
            DeleteTempLog(path);
        }
    }

    [Test]
    public void StartSession_OutOfOrderDispose_FreezesCompletedPrefixWhenLeaderCompletes()
    {
        var path = CreateTempLogPath();
        var log = new FileLlmRequestLog(path);

        try
        {
            var first = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "First");
            var second = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Second");
            var third = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Third");
            RecordSimpleTurn(first, "first-body");
            RecordSimpleTurn(second, "second-body");
            RecordSimpleTurn(third, "third-body");

            second.Dispose();
            Assert.That(log.ActiveSessionCount, Is.EqualTo(3));
            Assert.That(log.FrozenByteCount, Is.EqualTo(0));

            first.Dispose();
            Assert.That(log.ActiveSessionCount, Is.EqualTo(1));
            Assert.That(log.FrozenByteCount, Is.GreaterThan(0));

            third.RecordTurn(
                2,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "third-turn-2")],
                "third-done");
            third.Dispose();

            var text = File.ReadAllText(path);
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
            Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(path).Length));
            Assert.That(text, Does.Contain("Label: First"));
            Assert.That(text, Does.Contain("Label: Second"));
            Assert.That(text, Does.Contain("Label: Third"));
            Assert.That(text, Does.Contain("third-turn-2"));
            var firstSeparator = text.IndexOf("\n\n---\n\n", StringComparison.Ordinal);
            var secondSeparator = text.IndexOf("\n\n---\n\n", firstSeparator + 1, StringComparison.Ordinal);
            Assert.That(firstSeparator, Is.GreaterThan(0));
            Assert.That(secondSeparator, Is.GreaterThan(firstSeparator));
            Assert.That(text.IndexOf("Label: First", StringComparison.Ordinal), Is.LessThan(firstSeparator));
            Assert.That(text.IndexOf("Label: Second", StringComparison.Ordinal), Is.GreaterThan(firstSeparator));
            Assert.That(text.IndexOf("Label: Second", StringComparison.Ordinal), Is.LessThan(secondSeparator));
            Assert.That(text.IndexOf("Label: Third", StringComparison.Ordinal), Is.GreaterThan(secondSeparator));
        }
        finally
        {
            DeleteTempLog(path);
        }
    }

    [Test]
    public void StartSession_DisposeIsIdempotentAndIgnoresLateTurns()
    {
        var path = CreateTempLogPath();
        var log = new FileLlmRequestLog(path);

        try
        {
            var first = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "First");
            RecordSimpleTurn(first, "before-dispose");
            first.Dispose();
            first.Dispose();
            first.RecordTurn(
                2,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "after-dispose")],
                "late-response");

            var second = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Second");
            RecordSimpleTurn(second, "next-session");
            second.Dispose();

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("before-dispose"));
            Assert.That(text, Does.Contain("next-session"));
            Assert.That(text, Does.Not.Contain("after-dispose"));
            Assert.That(text, Does.Not.Contain("late-response"));
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        }
        finally
        {
            DeleteTempLog(path);
        }
    }

    [Test]
    public void BeginSession_FollowUp_FreezesPriorLegacySession()
    {
        var path = CreateTempLogPath();
        var log = new FileLlmRequestLog(path);

        try
        {
            log.BeginSession("old-model", "https://example.com", []);
            log.RecordTurn(
                1,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "legacy-first")],
                "legacy-first-response");
            log.BeginSession("new-model", "https://api.deepseek.com", []);

            Assert.That(log.ActiveSessionCount, Is.EqualTo(1));
            Assert.That(log.FrozenByteCount, Is.GreaterThan(0));

            log.RecordTurn(
                1,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "legacy-second")],
                "legacy-second-response");

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("legacy-first"));
            Assert.That(text, Does.Contain("legacy-second"));
            Assert.That(text, Does.Contain("\n\n---\n\n"));
            Assert.That(
                text.IndexOf("legacy-first-response", StringComparison.Ordinal),
                Is.LessThan(text.IndexOf("\n\n---\n\n", StringComparison.Ordinal)));
        }
        finally
        {
            DeleteTempLog(path);
        }
    }

    [Test]
    public void FlushTail_WhenLogFileExternallyDeleted_RecoversCleanlyWithoutNullPadding()
    {
        var path = CreateTempLogPath();
        var log = new FileLlmRequestLog(path);

        try
        {
            var first = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "First");
            RecordSimpleTurn(first, "first-body");
            first.Dispose();
            Assert.That(log.FrozenByteCount, Is.GreaterThan(0));

            File.Delete(path);

            var second = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Second");
            RecordSimpleTurn(second, "second-body");
            second.Dispose();

            var bytes = File.ReadAllBytes(path);
            var text = Encoding.UTF8.GetString(bytes);
            Assert.That(bytes, Does.Not.Contain((byte)0));
            Assert.That(text, Does.StartWith("LLM request log"));
            Assert.That(text, Does.Not.StartWith("\n\n---\n\n"));
            Assert.That(text, Does.Contain("second-body"));
            Assert.That(text, Does.Not.Contain("first-body"));
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        }
        finally
        {
            DeleteTempLog(path);
        }
    }

    [Test]
    public async Task OpenAiCompatibleChatClient_CompleteJsonAsync_DisposesSessionOnSuccessAndFailure()
    {
        var path = CreateTempLogPath();
        var log = new FileLlmRequestLog(path);

        try
        {
            var successHandler = new QueueHttpHandler(ChatCompletionJson("""{"title":"T"}"""));
            var successClient = new OpenAiCompatibleChatClient(
                log,
                new HttpClientPipelineTransport(new HttpClient(successHandler)));
            var content = await successClient.CompleteJsonAsync(
                "You generate school quizzes. Reply with a json object only.",
                "Topic: fractions",
                Settings);

            Assert.That(content, Does.Contain("\"title\""));
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
            Assert.That(log.FrozenByteCount, Is.GreaterThan(0));

            var failureHandler = new QueueHttpHandler(
                (HttpStatusCode.InternalServerError, """{"error":{"message":"provider failed"}}"""));
            var failureClient = new OpenAiCompatibleChatClient(
                log,
                new HttpClientPipelineTransport(new HttpClient(failureHandler)));
            Assert.ThrowsAsync<QuizGenerationException>(async () => await failureClient.CompleteJsonAsync(
                "You generate school quizzes. Reply with a json object only.",
                "Topic: fractions",
                Settings));

            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));

            var lengthHandler = new QueueHttpHandler(
                ChatCompletionJson("""{"title":"T","questions":[""", "length"));
            var lengthClient = new OpenAiCompatibleChatClient(
                log,
                new HttpClientPipelineTransport(new HttpClient(lengthHandler)));
            Assert.ThrowsAsync<QuizGenerationException>(async () => await lengthClient.CompleteJsonAsync(
                "You generate school quizzes. Reply with a json object only.",
                "Topic: fractions",
                Settings));
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        }
        finally
        {
            DeleteTempLog(path);
        }
    }

    [Test]
    public void StartSession_WhenFlushFails_DoesNotPinSessionOrBlockLaterFreezing()
    {
        var path = CreateTempLogPath();
        var log = new FileLlmRequestLog(path);

        try
        {
            var first = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "First");
            RecordSimpleTurn(first, "first-body");
            first.Dispose();
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));

            MakeReadOnly(path);
            Assert.That(
                () => log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Failed"),
                Throws.InstanceOf<IOException>().Or.InstanceOf<UnauthorizedAccessException>());
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));

            MakeWritable(path);
            var second = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Second");
            RecordSimpleTurn(second, "second-body");
            second.Dispose();

            var text = File.ReadAllText(path);
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
            Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(path).Length));
            Assert.That(text, Does.Contain("first-body"));
            Assert.That(text, Does.Contain("second-body"));
            Assert.That(text, Does.Not.Contain("Label: Failed"));
        }
        finally
        {
            MakeWritableIfExists(path);
            DeleteTempLog(path);
        }
    }

    [Test]
    public void BeginSession_WhenFlushFails_DoesNotPinLegacySession()
    {
        var path = CreateTempLogPath();
        var log = new FileLlmRequestLog(path);

        try
        {
            log.BeginSession("old-model", "https://example.com", []);
            log.RecordTurn(
                1,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "legacy-first")],
                "legacy-first-response");

            MakeReadOnly(path);
            Assert.That(
                () => log.BeginSession("new-model", "https://api.deepseek.com", []),
                Throws.InstanceOf<IOException>().Or.InstanceOf<UnauthorizedAccessException>());
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
            Assert.That(log.FrozenByteCount, Is.GreaterThan(0));

            MakeWritable(path);
            log.BeginSession("new-model", "https://api.deepseek.com", []);
            log.RecordTurn(
                1,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "legacy-second")],
                "legacy-second-response");

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("legacy-first"));
            Assert.That(text, Does.Contain("legacy-second"));
            Assert.That(text, Does.Contain("Model: new-model"));
        }
        finally
        {
            MakeWritableIfExists(path);
            DeleteTempLog(path);
        }
    }

    [Test]
    public async Task OpenAiCompatibleChatClient_CompleteJsonAsync_DisposesSessionOnCancellation()
    {
        var path = CreateTempLogPath();
        var log = new FileLlmRequestLog(path);
        var handler = new CancelingHttpHandler();
        var client = new OpenAiCompatibleChatClient(
            log,
            new HttpClientPipelineTransport(new HttpClient(handler)));

        try
        {
            using var cts = new CancellationTokenSource();
            var pending = client.CompleteJsonAsync(
                "You generate school quizzes. Reply with a json object only.",
                "Topic: fractions",
                Settings,
                cancellationToken: cts.Token);
            await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await cts.CancelAsync();

            Assert.CatchAsync<OperationCanceledException>(async () => await pending);
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        }
        finally
        {
            DeleteTempLog(path);
        }
    }

    [Test]
    public async Task OpenAiCompatibleChatClient_CompleteJsonAsync_DisposesOverlappingSessions()
    {
        var path = CreateTempLogPath();
        var log = new FileLlmRequestLog(path);

        try
        {
            var firstClient = new OpenAiCompatibleChatClient(
                log,
                new HttpClientPipelineTransport(new HttpClient(new QueueHttpHandler(ChatCompletionJson("""{"title":"A"}""")))));
            var secondClient = new OpenAiCompatibleChatClient(
                log,
                new HttpClientPipelineTransport(new HttpClient(new QueueHttpHandler(ChatCompletionJson("""{"title":"B"}""")))));

            var first = firstClient.CompleteJsonAsync(
                "You generate school quizzes. Reply with a json object only.",
                "Topic: fractions",
                Settings,
                new LlmChatCallOptions(SessionLabel: "Draft 1–4"));
            var second = secondClient.CompleteJsonAsync(
                "You generate school quizzes. Reply with a json object only.",
                "Topic: fractions",
                Settings,
                new LlmChatCallOptions(SessionLabel: "Draft 5–8"));
            await Task.WhenAll(first, second);

            var text = await File.ReadAllTextAsync(path);
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
            Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(path).Length));
            Assert.That(text, Does.Contain("Label: Draft 1–4"));
            Assert.That(text, Does.Contain("Label: Draft 5–8"));
        }
        finally
        {
            DeleteTempLog(path);
        }
    }

    private static void RecordSimpleTurn(ILlmRequestLogSession session, string body) =>
        session.RecordTurn(
            1,
            jsonObject: true,
            toolsEnabled: false,
            [new LlmRequestLogMessage("user", body)],
            body + "-response");

    private static void OverwriteAsciiMarker(string path, string original, string replacement)
    {
        Assert.That(replacement.Length, Is.EqualTo(original.Length));
        var bytes = File.ReadAllBytes(path);
        var needle = Encoding.ASCII.GetBytes(original);
        var index = IndexOf(bytes, needle);
        Assert.That(index, Is.GreaterThanOrEqualTo(0));
        Encoding.ASCII.GetBytes(replacement).CopyTo(bytes, index);
        File.WriteAllBytes(path, bytes);
    }

    private static int IndexOf(byte[] haystack, byte[] needle)
    {
        for (var start = 0; start <= haystack.Length - needle.Length; start++)
        {
            var matched = true;
            for (var offset = 0; offset < needle.Length; offset++)
            {
                if (haystack[start + offset] != needle[offset])
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
            {
                return start;
            }
        }

        return -1;
    }

    private static string ChatCompletionJson(string content, string finishReason = "stop")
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
            ["finish_reason"] = finishReason
        };
        var root = new JsonObject
        {
            ["id"] = "chatcmpl-test",
            ["object"] = "chat.completion",
            ["created"] = 1,
            ["model"] = "test-model",
            ["choices"] = new JsonArray(choice)
        };
        return root.ToJsonString();
    }

    private static string CreateTempLogPath() =>
        Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");

    private static void DeleteTempLog(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (directory is not null && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void MakeReadOnly(string path) =>
        File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);

    private static void MakeWritable(string path) =>
        File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);

    private static void MakeWritableIfExists(string path)
    {
        if (File.Exists(path))
        {
            MakeWritable(path);
        }
    }

    private sealed class CancelingHttpHandler : HttpMessageHandler
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("The canceled request should not complete.");
        }
    }
}
