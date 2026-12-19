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
        using var temp = new TempLog();
        var log = temp.Log;

        var first = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "First");
        first.RecordTurn(
            1,
            jsonObject: true,
            toolsEnabled: false,
            [new LlmRequestLogMessage("user", "marker-alpha")],
            "first-response");
        first.Dispose();

        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(temp.Path).Length));

        OverwriteAsciiMarker(temp.Path, "marker-alpha", "MARKER-FIXED");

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

        var text = File.ReadAllText(temp.Path);
        Assert.That(text, Does.Contain("MARKER-FIXED"));
        Assert.That(text, Does.Not.Contain("marker-alpha"));
        Assert.That(text, Does.Contain("\n\n---\n\n"));
        Assert.That(text, Does.Contain("======== Turn 2 ========"));
        Assert.That(text, Does.Contain("short"));
        Assert.That(text, Does.Not.Contain("long-payload-"));
        Assert.That(text, Does.Not.Contain("long-response-"));
        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(temp.Path).Length));
    }

    [Test]
    public void StartSession_OutOfOrderDispose_FreezesCompletedPrefixWhenLeaderCompletes()
    {
        using var temp = new TempLog();
        var log = temp.Log;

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

        var text = File.ReadAllText(temp.Path);
        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(temp.Path).Length));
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

    [Test]
    public void StartSession_DisposeIsIdempotentAndIgnoresLateTurns()
    {
        using var temp = new TempLog();
        var log = temp.Log;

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

        var text = File.ReadAllText(temp.Path);
        Assert.That(text, Does.Contain("before-dispose"));
        Assert.That(text, Does.Contain("next-session"));
        Assert.That(text, Does.Not.Contain("after-dispose"));
        Assert.That(text, Does.Not.Contain("late-response"));
        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
    }

    [Test]
    public void BeginSession_FollowUp_FreezesPriorLegacySession()
    {
        using var temp = new TempLog();
        var log = temp.Log;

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

        var text = File.ReadAllText(temp.Path);
        Assert.That(text, Does.Contain("legacy-first"));
        Assert.That(text, Does.Contain("legacy-second"));
        Assert.That(text, Does.Contain("\n\n---\n\n"));
        Assert.That(
            text.IndexOf("legacy-first-response", StringComparison.Ordinal),
            Is.LessThan(text.IndexOf("\n\n---\n\n", StringComparison.Ordinal)));
    }

    [Test]
    public void FlushTail_WhenLogFileExternallyDeleted_RecoversCleanlyWithoutNullPadding()
    {
        using var temp = new TempLog();
        var log = temp.Log;

        var first = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "First");
        RecordSimpleTurn(first, "first-body");
        first.Dispose();
        Assert.That(log.FrozenByteCount, Is.GreaterThan(0));

        File.Delete(temp.Path);

        var second = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Second");
        RecordSimpleTurn(second, "second-body");
        second.Dispose();

        var bytes = File.ReadAllBytes(temp.Path);
        var text = Encoding.UTF8.GetString(bytes);
        Assert.That(bytes, Does.Not.Contain((byte)0));
        Assert.That(text, Does.StartWith("LLM request log"));
        Assert.That(text, Does.Not.StartWith("\n\n---\n\n"));
        Assert.That(text, Does.Contain("second-body"));
        Assert.That(text, Does.Not.Contain("first-body"));
        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
    }

    [Test]
    public async Task OpenAiCompatibleChatClient_CompleteJsonAsync_DisposesSessionOnSuccessAndFailure()
    {
        using var temp = new TempLog();
        var log = temp.Log;

        var successClient = CreateClient(log, new QueueHttpHandler(ChatCompletionJson("""{"title":"T"}""")));
        var content = await successClient.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings);

        Assert.That(content, Does.Contain("\"title\""));
        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        Assert.That(log.FrozenByteCount, Is.GreaterThan(0));

        var failureClient = CreateClient(
            log,
            new QueueHttpHandler(
                (HttpStatusCode.InternalServerError, """{"error":{"message":"provider failed"}}""")));
        Assert.ThrowsAsync<QuizGenerationException>(async () => await failureClient.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings));
        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));

        var lengthClient = CreateClient(
            log,
            new QueueHttpHandler(ChatCompletionJson("""{"title":"T","questions":[""", "length")));
        Assert.ThrowsAsync<QuizGenerationException>(async () => await lengthClient.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings));
        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
    }

    [Test]
    public void StartSession_WhenFlushFails_DoesNotPinSessionOrBlockLaterFreezing()
    {
        using var temp = new TempLog();
        var log = temp.Log;

        var first = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "First");
        RecordSimpleTurn(first, "first-body");
        first.Dispose();
        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));

        using (LockLog(temp.Path))
        {
            Assert.That(
                () => log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Failed"),
                Throws.InstanceOf<IOException>());
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        }

        var second = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Second");
        RecordSimpleTurn(second, "second-body");
        second.Dispose();

        var text = File.ReadAllText(temp.Path);
        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(temp.Path).Length));
        Assert.That(text, Does.Contain("first-body"));
        Assert.That(text, Does.Contain("second-body"));
        Assert.That(text, Does.Not.Contain("Label: Failed"));
    }

    [Test]
    public void StartSession_WhenSiblingFlushFails_ActiveSessionStillFreezesOnDispose()
    {
        using var temp = new TempLog();
        var log = temp.Log;

        var first = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "First");
        RecordSimpleTurn(first, "first-body");
        Assert.That(log.ActiveSessionCount, Is.EqualTo(1));

        using (LockLog(temp.Path))
        {
            Assert.That(
                () => log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Failed"),
                Throws.InstanceOf<IOException>());
            Assert.That(log.ActiveSessionCount, Is.EqualTo(1));
            Assert.DoesNotThrow(first.Dispose);
        }

        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(temp.Path).Length));
        Assert.That(File.ReadAllText(temp.Path), Does.Contain("first-body"));
    }

    [Test]
    public void Dispose_WhenTailDirtyAndFlushFails_DoesNotThrow()
    {
        using var temp = new TempLog();
        var log = temp.Log;

        var first = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "First");
        RecordSimpleTurn(first, "first-body");

        using (LockLog(temp.Path))
        {
            Assert.That(
                () => first.RecordTurn(
                    2,
                    jsonObject: true,
                    toolsEnabled: false,
                    [new LlmRequestLogMessage("user", "dirty-turn")],
                    "dirty-response"),
                Throws.InstanceOf<IOException>());
            Assert.DoesNotThrow(first.Dispose);
            Assert.DoesNotThrow(first.Dispose);
        }

        var second = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Second");
        RecordSimpleTurn(second, "second-body");
        second.Dispose();

        var text = File.ReadAllText(temp.Path);
        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(temp.Path).Length));
        Assert.That(text, Does.Contain("dirty-turn"));
        Assert.That(text, Does.Contain("dirty-response"));
        Assert.That(text, Does.Contain("second-body"));
    }

    [Test]
    public void RecordTurn_AfterMixedStartSessionDispose_WritesToOpenLegacySession()
    {
        using var temp = new TempLog();
        var log = temp.Log;

        log.BeginSession("deepseek-flash", "https://api.deepseek.com", []);
        log.RecordTurn(
            1,
            jsonObject: true,
            toolsEnabled: false,
            [new LlmRequestLogMessage("user", "legacy-open")],
            "legacy-open-response");
        var started = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Started");
        RecordSimpleTurn(started, "started-body");
        started.Dispose();

        log.RecordTurn(
            2,
            jsonObject: true,
            toolsEnabled: false,
            [new LlmRequestLogMessage("user", "legacy-after-mix")],
            "legacy-after-mix-response");

        var text = File.ReadAllText(temp.Path);
        Assert.That(text, Does.Contain("legacy-after-mix"));
        Assert.That(text, Does.Contain("legacy-after-mix-response"));
        Assert.That(text, Does.Contain("started-body"));
        Assert.That(log.ActiveSessionCount, Is.EqualTo(2));
    }

    [Test]
    public void BeginSession_WhenFlushFails_DoesNotPinLegacySession()
    {
        using var temp = new TempLog();
        var log = temp.Log;

        log.BeginSession("old-model", "https://example.com", []);
        log.RecordTurn(
            1,
            jsonObject: true,
            toolsEnabled: false,
            [new LlmRequestLogMessage("user", "legacy-first")],
            "legacy-first-response");

        using (LockLog(temp.Path))
        {
            Assert.That(
                () => log.BeginSession("new-model", "https://api.deepseek.com", []),
                Throws.InstanceOf<IOException>());
            Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
            Assert.That(log.FrozenByteCount, Is.GreaterThan(0));
        }

        log.BeginSession("new-model", "https://api.deepseek.com", []);
        log.RecordTurn(
            1,
            jsonObject: true,
            toolsEnabled: false,
            [new LlmRequestLogMessage("user", "legacy-second")],
            "legacy-second-response");

        var text = File.ReadAllText(temp.Path);
        Assert.That(text, Does.Contain("legacy-first"));
        Assert.That(text, Does.Contain("legacy-second"));
        Assert.That(text, Does.Contain("Model: new-model"));
    }

    [Test]
    public async Task OpenAiCompatibleChatClient_CompleteJsonAsync_DisposesSessionOnCancellation()
    {
        using var temp = new TempLog();
        var log = temp.Log;
        var handler = new CancelingHttpHandler();
        var client = CreateClient(log, handler);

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

    [Test]
    public async Task OpenAiCompatibleChatClient_CompleteJsonAsync_DisposesOverlappingSessions()
    {
        using var temp = new TempLog();
        var log = temp.Log;
        var firstHandler = new GatedSuccessHandler(ChatCompletionJson("""{"title":"A"}"""));
        var secondHandler = new GatedSuccessHandler(ChatCompletionJson("""{"title":"B"}"""));
        var firstClient = CreateClient(log, firstHandler);
        var secondClient = CreateClient(log, secondHandler);

        var first = firstClient.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings,
            new LlmChatCallOptions(SessionLabel: "Draft 1–4"));
        await firstHandler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var second = secondClient.CompleteJsonAsync(
            "You generate school quizzes. Reply with a json object only.",
            "Topic: fractions",
            Settings,
            new LlmChatCallOptions(SessionLabel: "Draft 5–8"));
        await secondHandler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(log.ActiveSessionCount, Is.EqualTo(2));

        secondHandler.Release.TrySetResult();
        await second;
        Assert.That(log.ActiveSessionCount, Is.EqualTo(2));

        firstHandler.Release.TrySetResult();
        await first;

        var text = await File.ReadAllTextAsync(temp.Path);
        Assert.That(log.ActiveSessionCount, Is.EqualTo(0));
        Assert.That(log.FrozenByteCount, Is.EqualTo(new FileInfo(temp.Path).Length));
        Assert.That(text, Does.Contain("Label: Draft 1–4"));
        Assert.That(text, Does.Contain("Label: Draft 5–8"));
    }

    private static OpenAiCompatibleChatClient CreateClient(FileLlmRequestLog log, HttpMessageHandler handler) =>
        new(log, new HttpClientPipelineTransport(new HttpClient(handler)));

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
        var index = bytes.AsSpan().IndexOf(needle);
        Assert.That(index, Is.GreaterThanOrEqualTo(0));
        Encoding.ASCII.GetBytes(replacement).CopyTo(bytes, index);
        File.WriteAllBytes(path, bytes);
    }

    private static FileStream LockLog(string path) =>
        new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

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

    private sealed class TempLog : IDisposable
    {
        private readonly TempDirectory _directory = new();

        public TempLog()
        {
            Log = new FileLlmRequestLog(Path);
        }

        public string Path => _directory.File("llm-requests.log");

        public FileLlmRequestLog Log { get; }

        public void Dispose() => _directory.Dispose();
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

    private sealed class GatedSuccessHandler(string body) : HttpMessageHandler
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }
}
