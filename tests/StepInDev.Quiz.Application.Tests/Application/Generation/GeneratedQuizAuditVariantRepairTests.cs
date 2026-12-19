using System.Text.Json;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class GeneratedQuizAuditVariantRepairTests
{
    private static readonly string ImageId = new('a', QuizImage.IdLength);

    [Test]
    public async Task CreateVariant_SamePrompt_AuditorFixes_PreservingPointsAndRule()
    {
        var sourceRule = new OpenTextRule(OpenTextMode.Numeric, NumericTolerance: 0.01m);
        var source = ReadyQuiz(
            SourceOpenText("Корень из 2 с точностью до сотых?", "1.41", 2, sourceRule),
            SourceSingleChoice(
                "Какое число равно одной второй?",
                3,
                "2/4",
                "1/3",
                "2/3",
                "3/4"));
        var variantJson = QuizJson(
            OpenTextQuestion("Корень из 3 с точностью до сотых?", 5, "1,73"),
            SingleChoiceQuestion("Какое число равно одной второй?", 5, "3/6", "1/4", "2/5"));
        var auditJson = AuditSingleChoiceRewrite(
            2,
            "Какая дробь равна одной второй?",
            "3/6",
            "1/4",
            "2/5");
        var client = new FakeLlmChatClient(variantJson, auditJson);

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.ReasoningEffortsPerCall[1], Is.EqualTo(LlmReasoningEffort.Medium));
        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(items, Has.Count.EqualTo(2));
        Assert.That(items[0].TryGetProperty("validationError", out _), Is.False);
        Assert.That(
            items[1].GetProperty("validationError").GetString(),
            Does.Contain("формулировка совпадает"));
        Assert.That(items[1].TryGetProperty("source", out var auditSource), Is.True);
        Assert.That(auditSource.GetProperty("prompt").GetString(), Is.EqualTo("Какое число равно одной второй?"));
        Assert.That(result.Quiz.Questions, Has.Count.EqualTo(2));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("1,73"));
        Assert.That(result.Quiz.Questions[0].OpenTextRule, Is.EqualTo(sourceRule));
        Assert.That(result.Quiz.Questions[0].Points, Is.EqualTo(2));
        Assert.That(result.Quiz.Questions[1].Prompt, Is.EqualTo("Какая дробь равна одной второй?"));
        Assert.That(result.Quiz.Questions[1].Points, Is.EqualTo(3));
        Assert.That(
            result.Quiz.Questions[1].Choices.Single(choice => choice.IsCorrect).Text,
            Is.EqualTo("3/6"));
    }

    [Test]
    public async Task CreateVariant_UnfixableQuestion_DroppedFirstSurvives()
    {
        var client = new FakeLlmChatClient(TwoOpenTextVariantSameSecondPromptJson(), OkAuditJson(1, 2));

        var result = await new QuizVariantService(client).CreateVariant(
            new QuizVariantRequest(TwoOpenTextSource()),
            Settings);

        Assert.That(result.Quiz.Questions, Has.Count.EqualTo(1));
        Assert.That(result.Quiz.Questions[0].Prompt, Is.EqualTo("Чему равно 3+3?"));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(result.CopiedImageQuestions, Is.EqualTo(0));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task CreateVariant_AuditorRewriteBackToSource_Dropped()
    {
        var auditJson = FixedOpenTextAuditJson(2, "Чему равно 3+3?", "7");
        var client = new FakeLlmChatClient(TwoOpenTextVariantSameSecondPromptJson(), auditJson);

        var result = await new QuizVariantService(client).CreateVariant(
            new QuizVariantRequest(TwoOpenTextSource()),
            Settings);

        Assert.That(result.Quiz.Questions, Has.Count.EqualTo(1));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public void CreateVariant_SingleTextPlusImage_AuditorCannotFix_Throws()
    {
        var imageQuestion = SourceSingleChoice("Что на рисунке?", 1, "Круг", "Квадрат", "Треугольник", "Овал")
            with { ImageId = ImageId };
        var source = ReadyQuiz(
            SourceOpenText("Чему равно 2+2?", "4"),
            imageQuestion);
        var variantJson = QuizJson(OpenTextQuestion("Чему равно 2+2?", 1, "6"));
        var client = new FakeLlmChatClient(variantJson, OkAuditJson(1));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("формулировка совпадает"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task CreateVariant_LeadingImageQuestion_AuditNumberMatchesValidationError()
    {
        var imageQuestion = SourceSingleChoice("Что на рисунке?", 1, "Круг", "Квадрат", "Треугольник", "Овал")
            with { ImageId = ImageId };
        var source = ReadyQuiz(
            imageQuestion,
            SourceOpenText("Чему равно 2+2?", "4", points: 2));
        var variantJson = QuizJson(OpenTextQuestion("Чему равно 2+2?", 1, "6"));
        var auditJson = FixedOpenTextAuditJson(2, "Чему равно 3+3?", "6");
        var client = new FakeLlmChatClient(variantJson, auditJson);

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(items, Has.Count.EqualTo(1));
        Assert.That(items[0].GetProperty("number").GetInt32(), Is.EqualTo(2));
        Assert.That(
            items[0].GetProperty("validationError").GetString(),
            Does.Contain("У вопроса 2"));
        Assert.That(
            items[0].GetProperty("validationError").GetString(),
            Does.Contain("формулировка совпадает"));
        Assert.That(result.CopiedImageQuestions, Is.EqualTo(1));
        Assert.That(result.Quiz.Questions, Has.Count.EqualTo(2));
        Assert.That(result.Quiz.Questions[0].Prompt, Is.EqualTo("Что на рисунке?"));
        Assert.That(result.Quiz.Questions[0].ImageId, Is.EqualTo(ImageId));
        Assert.That(result.Quiz.Questions[1].Prompt, Is.EqualTo("Чему равно 3+3?"));
        Assert.That(result.Quiz.Questions[1].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(result.Quiz.Questions[1].Points, Is.EqualTo(2));
    }

    [Test]
    public async Task CreateVariant_WrongType_AuditorFixesAsSourceType()
    {
        var source = ReadyQuiz(SourceOpenText("Чему равно 2+2?", "4", points: 2));
        var variantJson = QuizJson(SingleChoiceQuestion("Какое равно половине?", 1, "3/6", "1/3", "2/5"));
        var auditJson = FixedOpenTextAuditJson(1, "Чему равно 3+3?", "6");
        var client = new FakeLlmChatClient(variantJson, auditJson);

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        var items = AuditItems(client.UserPrompts[1]);
        Assert.That(items[0].GetProperty("type").GetString(), Is.EqualTo("open-text"));
        Assert.That(
            items[0].GetProperty("validationError").GetString(),
            Does.Contain("тип должен остаться «open-text»"));
        Assert.That(items[0].TryGetProperty("source", out _), Is.True);
        Assert.That(result.Quiz.Questions, Has.Count.EqualTo(1));
        Assert.That(result.Quiz.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(result.Quiz.Questions[0].Prompt, Is.EqualTo("Чему равно 3+3?"));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(result.Quiz.Questions[0].Points, Is.EqualTo(2));
    }

    private static QuizContent TwoOpenTextSource() =>
        ReadyQuiz(
            SourceOpenText("Чему равно 2+2?", "4", points: 1),
            SourceOpenText("Чему равно 3+3?", "6", points: 2));

    private static string TwoOpenTextVariantSameSecondPromptJson() =>
        QuizJson(
            OpenTextQuestion("Чему равно 3+3?", 1, "6"),
            OpenTextQuestion("Чему равно 3+3?", 2, "7"));

    private static List<JsonElement> AuditItems(string userPrompt)
    {
        const string marker = "Questions to audit:\n";
        var markerIndex = userPrompt.LastIndexOf(marker, StringComparison.Ordinal);
        var jsonStart = markerIndex >= 0
            ? markerIndex + marker.Length
            : userPrompt.IndexOf('[', StringComparison.Ordinal);
        Assert.That(jsonStart, Is.GreaterThanOrEqualTo(0));
        using var document = JsonDocument.Parse(userPrompt[jsonStart..]);
        return document.RootElement.EnumerateArray().Select(item => item.Clone()).ToList();
    }

    private static QuizContent ReadyQuiz(params QuestionContent[] questions) =>
        new(Guid.NewGuid(), "T", "AAAA2B", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, questions);

    private static QuestionContent SourceOpenText(
        string prompt,
        string answer,
        int points = 1,
        OpenTextRule? rule = null) =>
        new(Guid.NewGuid(), prompt, QuestionType.OpenText, answer, [], points, OpenTextRule: rule);

    private static QuestionContent SourceSingleChoice(
        string prompt,
        int points,
        string correct,
        string wrong1,
        string wrong2,
        string wrong3) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.SingleChoice,
            string.Empty,
            [
                new ChoiceContent(Guid.NewGuid(), correct, true),
                new ChoiceContent(Guid.NewGuid(), wrong1, false),
                new ChoiceContent(Guid.NewGuid(), wrong2, false),
                new ChoiceContent(Guid.NewGuid(), wrong3, false)
            ],
            points);

    private static string QuizJson(params string[] questions) =>
        $$"""{"title":"T","questions":[{{string.Join(",", questions)}}]}""";

    private static string SingleChoiceQuestion(
        string prompt,
        int points,
        string correct,
        string wrong1,
        string wrong2) =>
        $$"""{"prompt":{{JsonSerializer.Serialize(prompt)}},"type":"single-choice","points":{{points}},"choices":[{"text":{{JsonSerializer.Serialize(correct)}},"isCorrect":true},{"text":{{JsonSerializer.Serialize(wrong1)}},"isCorrect":false},{"text":{{JsonSerializer.Serialize(wrong2)}},"isCorrect":false}]}""";

    private static string OpenTextQuestion(string prompt, int points, string answer) =>
        $$"""{"prompt":{{JsonSerializer.Serialize(prompt)}},"type":"open-text","points":{{points}},"acceptedAnswer":{{JsonSerializer.Serialize(answer)}}}""";

    private static string AuditSingleChoiceRewrite(
        int number,
        string prompt,
        string correct,
        string wrong1,
        string wrong2) =>
        $$"""{"results":[{"number":{{number}},"ok":false,"reason":"Fix the question.","prompt":{{JsonSerializer.Serialize(prompt)}},"choices":[{"text":{{JsonSerializer.Serialize(correct)}},"isCorrect":true},{"text":{{JsonSerializer.Serialize(wrong1)}},"isCorrect":false},{"text":{{JsonSerializer.Serialize(wrong2)}},"isCorrect":false}]}]}""";
}
