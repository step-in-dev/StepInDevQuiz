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
                ],
                """{"title":"Fractions"}""");

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Model: deepseek-flash"));
            Assert.That(text, Does.Contain("URL: https://api.deepseek.com"));
            Assert.That(text, Does.Contain("Tools: list_files, grep, read_file"));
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
                ],
                "tool_call grep {\"pattern\":\"fraction\"}");
            log.RecordTurn(
                2,
                jsonObject: true,
                toolsEnabled: false,
                [
                    new LlmRequestLogMessage("user", "Return the quiz as a json object only.")
                ],
                """{"title":"Fractions"}""");

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Turn 2"));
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
    public void BeginSession_OnNewLog_OverwritesExistingFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "stale from previous run");
        var log = new FileLlmRequestLog(path);

        try
        {
            log.BeginSession("new-model", "https://api.deepseek.com", []);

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
    public void BeginSession_FollowUp_AppendsWithSeparator()
    {
        var path = Path.Combine(Path.GetTempPath(), "stepindev-quiz-tests", Guid.NewGuid().ToString("N"), "llm-requests.log");
        var log = new FileLlmRequestLog(path);

        try
        {
            log.BeginSession("old-model", "https://example.com", []);
            log.RecordTurn(1, jsonObject: true, toolsEnabled: false, [new LlmRequestLogMessage("user", "stale")], "stale-response");
            log.BeginSession("new-model", "https://api.deepseek.com", []);
            log.RecordTurn(1, jsonObject: true, toolsEnabled: false, [new LlmRequestLogMessage("user", "audit")], "audit-response");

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
}
