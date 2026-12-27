using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Infrastructure.Llm;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class FileLlmRequestLogTests
{
    [Test]
    public void StartSessionAndRecordTurn_WritesPromptsWithoutApiKey()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            using var session = log.StartSession(
                "deepseek-flash",
                "https://api.deepseek.com",
                ["list_files", "grep", "read_file"]);
            session.RecordTurn(
                1,
                jsonObject: false,
                toolsEnabled: true,
                [
                    new LlmRequestLogMessage("system", "You generate school quizzes."),
                    new LlmRequestLogMessage("user", "Grade: Year 7")
                ],
                """{"title":"Fractions"}""",
                usage: new LlmTurnUsage { InputTokens = 10, OutputTokens = 2, TotalTokens = 12 },
                reasoningEffort: LlmReasoningEffort.Medium);

            var text = File.ReadAllText(path).ReplaceLineEndings("\n");
            Assert.That(text, Does.Contain("Model: deepseek-flash"));
            Assert.That(text, Does.Contain("URL: https://api.deepseek.com"));
            Assert.That(text, Does.Contain("Tools: list_files, grep, read_file\nUsage:"));
            Assert.That(text, Does.Not.Contain("read_fileUsage:"));
            Assert.That(text, Does.Contain("reasoning_effort: medium"));
            Assert.That(text, Does.Contain("Turn 1"));
            Assert.That(text, Does.Contain("--- system ---"));
            Assert.That(text, Does.Contain("You generate school quizzes."));
            Assert.That(text, Does.Contain("--- user ---"));
            Assert.That(text, Does.Contain("Grade: Year 7"));
            Assert.That(text, Does.Contain("--- assistant ---"));
            Assert.That(text, Does.Contain("""{"title":"Fractions"}"""));
            Assert.That(text, Does.Not.Contain("sk-"));
            Assert.That(text, Does.Contain("The API key is not written"));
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

    [Test]
    public void RecordTurn_KeepsOnlyTheLatestTurnAndResponse()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            using var session = log.StartSession(
                "deepseek-flash",
                "https://api.deepseek.com",
                ["list_files", "grep", "read_file"]);
            session.RecordTurn(
                1,
                jsonObject: false,
                toolsEnabled: true,
                [
                    new LlmRequestLogMessage("system", "You generate school quizzes."),
                    new LlmRequestLogMessage("user", "Grade: Year 7")
                ],
                "tool_call grep {\"pattern\":\"fraction\"}");
            session.RecordTurn(
                2,
                jsonObject: true,
                toolsEnabled: false,
                [
                    new LlmRequestLogMessage("user", "Return the quiz as a json object only.")
                ],
                """{"title":"Fractions"}""");

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Turn 2"));
            Assert.That(text, Does.Contain("reasoning_effort: omitted"));
            Assert.That(text, Does.Contain("Return the quiz as a json object only."));
            Assert.That(text, Does.Contain("--- assistant ---"));
            Assert.That(text, Does.Contain("""{"title":"Fractions"}"""));
            Assert.That(text, Does.Not.Contain("Turn 1"));
            Assert.That(text, Does.Not.Contain("Grade: Year 7"));
            Assert.That(text, Does.Not.Contain("tool_call grep"));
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

    [Test]
    public void StartSession_OnNewLog_OverwritesExistingFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "stale from previous run");
        var log = new FileLlmRequestLog(path);

        try
        {
            using var session = log.StartSession("new-model", "https://api.deepseek.com", []);

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Model: new-model"));
            Assert.That(text, Does.Not.Contain("stale from previous run"));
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

    [Test]
    public void StartSession_FollowUp_AppendsWithSeparator()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            using (var first = log.StartSession("old-model", "https://example.com", []))
            {
                first.RecordTurn(1, jsonObject: true, toolsEnabled: false, [new LlmRequestLogMessage("user", "stale")], "stale-response");
            }

            using var second = log.StartSession("new-model", "https://api.deepseek.com", []);
            second.RecordTurn(1, jsonObject: true, toolsEnabled: false, [new LlmRequestLogMessage("user", "audit")], "audit-response");

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Model: old-model"));
            Assert.That(text, Does.Contain("stale"));
            Assert.That(text, Does.Contain("stale-response"));
            Assert.That(text, Does.Contain("\n\n---\n\n"));
            Assert.That(text, Does.Contain("Model: new-model"));
            Assert.That(text, Does.Contain("audit"));
            Assert.That(text, Does.Contain("audit-response"));
            Assert.That(text.IndexOf("stale-response", StringComparison.Ordinal), Is.LessThan(text.IndexOf("\n\n---\n\n", StringComparison.Ordinal)));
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

    [Test]
    public void RecordTurn_WithUsage_WritesPerTurnAndSessionTotal()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            using var session = log.StartSession("deepseek-flash", "https://api.deepseek.com", []);
            session.RecordTurn(
                1,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "Grade: Year 7")],
                """{"title":"Fractions"}""",
                usage: new LlmTurnUsage
                {
                    InputTokens = 6840,
                    OutputTokens = 85,
                    TotalTokens = 6925,
                    CachedInputTokens = 6400,
                    UncachedInputTokens = 440,
                    ReasoningTokens = 32,
                    FinishReason = "stop",
                    DurationMs = 1420
                });

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Usage:"));
            Assert.That(text, Does.Contain("#1: in=6840 (cached=6400, uncached=440) out=85 (reasoning=32) total=6925 | 1420ms | stop"));
            Assert.That(text, Does.Contain("Session total (1 turn): in=6840 (cached=6400, uncached=440, cache_hit=94%) out=85 (reasoning=32) total=6925 | 1420ms"));
            Assert.That(text, Does.Contain("======== Turn 1 ========"));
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

    [Test]
    public void RecordTurn_MultiTurnWithUsage_PreservesEarlierTurnUsageWhileKeepingLatestMessages()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            using var session = log.StartSession("deepseek-flash", "https://api.deepseek.com", ["list_files"]);
            session.RecordTurn(
                1,
                jsonObject: false,
                toolsEnabled: true,
                [
                    new LlmRequestLogMessage("system", "You generate school quizzes."),
                    new LlmRequestLogMessage("user", "Grade: Year 7")
                ],
                "tool_call list_files {}",
                usage: new LlmTurnUsage
                {
                    InputTokens = 6840,
                    OutputTokens = 85,
                    TotalTokens = 6925,
                    CachedInputTokens = 6400,
                    UncachedInputTokens = 440,
                    ReasoningTokens = 32,
                    FinishReason = "tool_calls",
                    DurationMs = 1420
                });
            session.RecordTurn(
                2,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "Return the quiz as a json object only.")]);
            session.RecordTurn(
                2,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "Return the quiz as a json object only.")],
                """{"title":"Fractions"}""",
                usage: new LlmTurnUsage
                {
                    InputTokens = 14210,
                    OutputTokens = 3420,
                    TotalTokens = 17630,
                    CachedInputTokens = 6912,
                    UncachedInputTokens = 7298,
                    ReasoningTokens = 1180,
                    FinishReason = "stop",
                    DurationMs = 18450
                });

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Not.Contain("Turn 1"));
            Assert.That(text, Does.Not.Contain("Grade: Year 7"));
            Assert.That(text, Does.Contain("#1: in=6840 (cached=6400, uncached=440) out=85 (reasoning=32) total=6925 | 1420ms | tool_calls"));
            Assert.That(text, Does.Contain("#2: in=14210 (cached=6912, uncached=7298) out=3420 (reasoning=1180) total=17630 | 18450ms | stop"));
            Assert.That(text, Does.Contain("Session total (2 turns): in=21050 (cached=13312, uncached=7738, cache_hit=63%) out=3505 (reasoning=1212) total=24555 | 19870ms"));
            Assert.That(text, Does.Contain("======== Turn 2 ========"));
            Assert.That(text, Does.Contain("""{"title":"Fractions"}"""));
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

    [Test]
    public void StartSession_FollowUp_ResetsUsageForNewSessionAndPreservesPriorSessionUsage()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            using (var first = log.StartSession("old-model", "https://example.com", []))
            {
                first.RecordTurn(
                    1,
                    jsonObject: true,
                    toolsEnabled: false,
                    [new LlmRequestLogMessage("user", "first")],
                    "first-response",
                    usage: new LlmTurnUsage
                    {
                        InputTokens = 100,
                        OutputTokens = 10,
                        TotalTokens = 110,
                        CachedInputTokens = 50,
                        UncachedInputTokens = 50,
                        ReasoningTokens = 5,
                        FinishReason = "stop",
                        DurationMs = 100
                    });
            }

            using var second = log.StartSession("new-model", "https://api.deepseek.com", []);
            second.RecordTurn(
                1,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "second")],
                "second-response",
                usage: new LlmTurnUsage
                {
                    InputTokens = 200,
                    OutputTokens = 20,
                    TotalTokens = 220,
                    CachedInputTokens = 100,
                    UncachedInputTokens = 100,
                    ReasoningTokens = 10,
                    FinishReason = "stop",
                    DurationMs = 200
                });

            var text = File.ReadAllText(path);
            var firstTotal = "Session total (1 turn): in=100 (cached=50, uncached=50, cache_hit=50%) out=10 (reasoning=5) total=110 | 100ms";
            var secondTotal = "Session total (1 turn): in=200 (cached=100, uncached=100, cache_hit=50%) out=20 (reasoning=10) total=220 | 200ms";
            Assert.That(text, Does.Contain(firstTotal));
            Assert.That(text, Does.Contain(secondTotal));
            Assert.That(text.IndexOf(firstTotal, StringComparison.Ordinal), Is.LessThan(text.IndexOf("\n\n---\n\n", StringComparison.Ordinal)));
            Assert.That(text.IndexOf(secondTotal, StringComparison.Ordinal), Is.GreaterThan(text.IndexOf("\n\n---\n\n", StringComparison.Ordinal)));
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

    [Test]
    public void RecordTurn_WithUsageWithoutOptionalDetails_OmitsCacheAndReasoningSegments()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            using var session = log.StartSession("deepseek-flash", "https://api.deepseek.com", []);
            session.RecordTurn(
                1,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "Grade: Year 7")],
                """{"title":"Fractions"}""",
                usage: new LlmTurnUsage
                {
                    InputTokens = 10,
                    OutputTokens = 5,
                    TotalTokens = 15
                });

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Usage:"));
            Assert.That(text, Does.Contain("#1: in=10 out=5 total=15"));
            Assert.That(text, Does.Contain("Session total (1 turn): in=10 out=5 total=15"));
            Assert.That(text, Does.Not.Contain("(cached="));
            Assert.That(text, Does.Not.Contain("cache_hit="));
            Assert.That(text, Does.Not.Contain("(reasoning="));
            Assert.That(text, Does.Not.Contain("reasoning_chars="));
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

    [Test]
    public void RecordTurn_WithReasoningCharsOnly_WritesReasoningCharsSegments()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            using var session = log.StartSession("deepseek-flash", "https://api.deepseek.com", []);
            session.RecordTurn(
                1,
                jsonObject: true,
                toolsEnabled: false,
                [new LlmRequestLogMessage("user", "Grade: Year 7")],
                """{"title":"Fractions"}""",
                usage: new LlmTurnUsage
                {
                    InputTokens = 100,
                    OutputTokens = 10,
                    TotalTokens = 110,
                    CachedInputTokens = 40,
                    UncachedInputTokens = 60,
                    ReasoningChars = 42,
                    FinishReason = "stop",
                    DurationMs = 100
                });

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("#1: in=100 (cached=40, uncached=60) out=10 (reasoning_chars=42) total=110 | 100ms | stop"));
            Assert.That(text, Does.Contain("Session total (1 turn): in=100 (cached=40, uncached=60, cache_hit=40%) out=10 (reasoning_chars=42) total=110 | 100ms"));
            Assert.That(text, Does.Not.Contain("(reasoning="));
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

    [Test]
    public void StartSession_ConcurrentTurns_DoNotClobberSiblingSessions()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            var first = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Draft 1–4");
            var second = log.StartSession("deepseek-flash", "https://api.deepseek.com", [], "Draft 5–7");

            Parallel.For(0, 20, index =>
            {
                var session = index % 2 == 0 ? first : second;
                var label = index % 2 == 0 ? "first-body" : "second-body";
                session.RecordTurn(
                    1,
                    jsonObject: true,
                    toolsEnabled: false,
                    [new LlmRequestLogMessage("user", label + index)],
                    label + "-response",
                    usage: new LlmTurnUsage
                    {
                        InputTokens = index % 2 == 0 ? 10 : 20,
                        OutputTokens = 1,
                        TotalTokens = index % 2 == 0 ? 11 : 21
                    });
            });

            var text = File.ReadAllText(path).ReplaceLineEndings("\n");
            Assert.That(text, Does.Contain("Label: Draft 1–4\n"));
            Assert.That(text, Does.Contain("Label: Draft 5–7\n"));
            Assert.That(text, Does.Not.Contain("Draft 1–4Usage:"));
            Assert.That(text, Does.Not.Contain("Draft 5–7Usage:"));
            Assert.That(text, Does.Contain("\n\n---\n\n"));
            Assert.That(text, Does.Contain("first-body"));
            Assert.That(text, Does.Contain("second-body"));
            Assert.That(text, Does.Contain("Session total (1 turn): in=10 out=1 total=11"));
            Assert.That(text, Does.Contain("Session total (1 turn): in=20 out=1 total=21"));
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
}
