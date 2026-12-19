using System.ClientModel.Primitives;
using System.Text.Json.Nodes;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Infrastructure.Llm;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class GeneratedQuizAuditorRetryTests
{
    private const string QuizJson = """
        {
          "title": "Capitals",
          "questions": [
            {
              "prompt": "Pick one",
              "type": "single-choice",
              "points": 4,
              "choices": [
                { "text": "Paris", "isCorrect": true },
                { "text": "paris", "isCorrect": false },
                { "text": "Lyon", "isCorrect": false }
              ]
            }
          ]
        }
        """;

    private const string AuditRewriteJson =
        """{"results":[{"number":1,"ok":false,"reason":"Duplicate choice text.","tier":"apply","prompt":"Pick one","choices":[{"text":"Paris","isCorrect":true},{"text":"Lyon","isCorrect":false},{"text":"Marseille","isCorrect":false}]}]}""";

    private static readonly int[] DraftAscendingPoints = [1, 2, 3];

    [Test]
    public async Task Generate_AuditThrowsEmptyResponse_RetriesOnceWithSameParametersAndAppliesRewrite()
    {
        var client = new FakeLlmChatClient(QuizJson, AuditRewriteJson)
        {
            ExceptionOnCall = QuizGenerationException.EmptyResponse(),
            ExceptionAtCallNumbers = [2]
        };
        var reported = new List<LlmToolActivity>();

        var generated = await new QuizGenerationService(client).Generate(
            Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings,
            toolProgress: new CollectingProgress(reported));

        AssertRewriteApplied(generated);
        Assert.That(client.CallCount, Is.EqualTo(3));
        AssertSameAuditCall(client);
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(CheckingQuestionsStatusOnly));
    }

    [Test]
    public async Task Generate_AuditReturnsBlank_RetriesOnceWithSameParametersAndAppliesRewrite()
    {
        var client = new FakeLlmChatClient(QuizJson, "", AuditRewriteJson);
        var reported = new List<LlmToolActivity>();

        var generated = await new QuizGenerationService(client).Generate(
            Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings,
            toolProgress: new CollectingProgress(reported));

        AssertRewriteApplied(generated);
        Assert.That(client.CallCount, Is.EqualTo(3));
        AssertSameAuditCall(client);
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Is.EqualTo(CheckingQuestionsStatusOnly));
    }

    [Test]
    public async Task Generate_AuditEmptyTwice_FallsBackToDraftWithoutThirdAttempt()
    {
        var client = new FakeLlmChatClient(MixedTypesJson(), "", "");

        var generated = await new QuizGenerationService(client).Generate(
            Request("Year 7 fractions", 3),
            Settings);

        AssertFallbackDraft(generated, client);
    }

    [Test]
    public async Task Generate_AuditThrowsEmptyResponseTwice_FallsBackToDraftWithoutThirdAttempt()
    {
        var client = new FakeLlmChatClient(MixedTypesJson())
        {
            ExceptionOnCall = QuizGenerationException.EmptyResponse(),
            ExceptionAtCallNumbers = [2, 3]
        };

        var generated = await new QuizGenerationService(client).Generate(
            Request("Year 7 fractions", 3),
            Settings);

        AssertFallbackDraft(generated, client);
    }

    [Test]
    public async Task Generate_AuditThrowsNonEmptyQuizGenerationException_DoesNotRetry()
    {
        var client = new FakeLlmChatClient(SingleChoiceJson())
        {
            ExceptionOnCall = new QuizGenerationException("Ответ модели оборвался до полного JSON."),
            ExceptionAtCallNumbers = [2]
        };

        var generated = await new QuizGenerationService(client).Generate(
            Request("Fractions", 1, QuizGenerationQuestionTypes.SingleChoice),
            Settings);

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Which equals one half?"));
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["2/4", "1/3", "2/3", "1/4"]));
    }

    [Test]
    public async Task Generate_EndToEndWithFileLlmRequestLog_PreservesEmptyAttemptReasoningAndLogsRetryResponse()
    {
        const string reasoning = "Choice text differs only by case; rewrite the distractors.";
        var path = Path.Combine(
            Path.GetTempPath(),
            "stepindev-quiz-tests",
            Guid.NewGuid().ToString("N"),
            "llm-requests.log");
        const string emptyAttemptUsage = """
            {
              "prompt_tokens": 777,
              "completion_tokens": 888,
              "total_tokens": 1665
            }
            """;
        var handler = new QueueHttpHandler(
            ChatCompletionJson(QuizJson),
            ChatCompletionJson("", reasoningContent: reasoning, usageJson: emptyAttemptUsage),
            ChatCompletionJson(AuditRewriteJson));
        var log = new FileLlmRequestLog(path);
        var client = new OpenAiCompatibleChatClient(log, new HttpClientPipelineTransport(new HttpClient(handler)));

        try
        {
            var generated = await new QuizGenerationService(client).Generate(
                Request("Capitals", 1, QuizGenerationQuestionTypes.SingleChoice),
                Settings);

            AssertRewriteApplied(generated);
            var text = await File.ReadAllTextAsync(path);
            const string separator = "\n\n---\n\n";
            var lastSeparator = text.LastIndexOf(separator, StringComparison.Ordinal);
            Assert.That(lastSeparator, Is.GreaterThan(0));
            var beforeRetry = text[..lastSeparator];
            var afterRetry = text[(lastSeparator + separator.Length)..];
            Assert.That(beforeRetry, Does.Contain("(empty content)"));
            Assert.That(beforeRetry, Does.Contain("--- reasoning_content ---"));
            Assert.That(beforeRetry, Does.Contain(reasoning));
            Assert.That(beforeRetry, Does.Contain("Usage:"));
            Assert.That(beforeRetry, Does.Contain("in=777"));
            Assert.That(beforeRetry, Does.Contain("out=888"));
            Assert.That(afterRetry, Does.Contain(AuditRewriteJson));
            Assert.That(afterRetry, Does.Not.Contain("(empty content)"));
            Assert.That(afterRetry, Does.Not.Contain("in=777"));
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

    private static void AssertFallbackDraft(GeneratedQuiz generated, FakeLlmChatClient client)
    {
        Assert.That(client.CallCount, Is.EqualTo(3));
        Assert.That(
            generated.Questions.Select(question => question.Points).ToList(),
            Is.EqualTo(DraftAscendingPoints));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Write one half as a decimal."));
    }

    private static void AssertRewriteApplied(GeneratedQuiz generated)
    {
        Assert.That(generated.Questions[0].Points, Is.EqualTo(2));
        Assert.That(
            generated.Questions[0].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Paris", "Lyon", "Marseille"]));
    }

    private static void AssertSameAuditCall(FakeLlmChatClient client)
    {
        Assert.That(client.SystemPrompts[1], Is.EqualTo(client.SystemPrompts[2]));
        Assert.That(client.UserPrompts[1], Is.EqualTo(client.UserPrompts[2]));
        Assert.That(client.ReasoningEffortsPerCall[1], Is.EqualTo(LlmReasoningEffort.Medium));
        Assert.That(client.ReasoningEffortsPerCall[2], Is.EqualTo(LlmReasoningEffort.Medium));
    }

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
