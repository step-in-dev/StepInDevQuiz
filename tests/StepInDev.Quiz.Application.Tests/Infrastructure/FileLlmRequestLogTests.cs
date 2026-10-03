using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Infrastructure.Llm;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class FileLlmRequestLogTests
{
    [Test]
    public void BeginSessionAndRecordTurn_WritesPromptsWithoutApiKey()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            log.BeginSession(
                "deepseek-flash",
                "https://api.deepseek.com",
                ["list_files", "grep", "read_file"]);
            log.RecordTurn(
                1,
                jsonObject: false,
                toolsEnabled: true,
                [
                    new LlmRequestLogMessage("system", "You generate school quizzes."),
                    new LlmRequestLogMessage("user", "Grade: Year 7")
                ]);

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Model: deepseek-flash"));
            Assert.That(text, Does.Contain("URL: https://api.deepseek.com"));
            Assert.That(text, Does.Contain("Tools: list_files, grep, read_file"));
            Assert.That(text, Does.Contain("Turn 1"));
            Assert.That(text, Does.Contain("--- system ---"));
            Assert.That(text, Does.Contain("You generate school quizzes."));
            Assert.That(text, Does.Contain("--- user ---"));
            Assert.That(text, Does.Contain("Grade: Year 7"));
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
    public void RecordToolCall_AppendsElapsedTimeAfterTurn()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            log.BeginSession(
                "deepseek-flash",
                "https://api.deepseek.com",
                ["list_files", "grep", "read_file"]);
            log.RecordTurn(
                1,
                jsonObject: false,
                toolsEnabled: true,
                [
                    new LlmRequestLogMessage("system", "You generate school quizzes."),
                    new LlmRequestLogMessage("user", "Grade: Year 7")
                ]);
            log.RecordToolCall(
                "grep",
                """{"pattern":"fraction","path":"notes.md"}""",
                TimeSpan.FromMilliseconds(142),
                812);

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Turn 1"));
            Assert.That(text, Does.Contain("======== Tool grep ========"));
            Assert.That(text, Does.Contain("elapsed_ms: 142"));
            Assert.That(text, Does.Contain("""arguments: {"pattern":"fraction","path":"notes.md"}"""));
            Assert.That(text, Does.Contain("result_chars: 812"));
            Assert.That(text.IndexOf("Turn 1", StringComparison.Ordinal), Is.LessThan(text.IndexOf("Tool grep", StringComparison.Ordinal)));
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
    public void BeginSession_OverwritesPreviousLog()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            log.BeginSession("old-model", "https://example.com", []);
            log.RecordTurn(1, jsonObject: true, toolsEnabled: false, [new LlmRequestLogMessage("user", "stale")]);
            log.RecordToolCall("grep", """{"pattern":"stale-pattern"}""", TimeSpan.FromMilliseconds(12), 40);
            log.BeginSession("new-model", "https://api.deepseek.com", []);

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Model: new-model"));
            Assert.That(text, Does.Not.Contain("old-model"));
            Assert.That(text, Does.Not.Contain("stale"));
            Assert.That(text, Does.Not.Contain("Tool grep"));
            Assert.That(text, Does.Not.Contain("stale-pattern"));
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
