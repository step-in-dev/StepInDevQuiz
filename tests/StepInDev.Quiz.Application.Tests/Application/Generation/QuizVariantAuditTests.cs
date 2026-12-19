using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using static StepInDev.Quiz.Application.Tests.Support.GenerationFixtures;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizVariantAuditTests
{
    private static readonly LlmSettings Settings = new("https://api.deepseek.com", "test-key", "deepseek-flash");
    private static readonly string ImageId = new string('a', QuizImage.IdLength);
    private static readonly int[] AllTypesPoints = [2, 3, 1, 4, 2];

    [Test]
    public async Task CreateVariant_AuditsAllTextTypes_AndSendsSourcePayload()
    {
        var source = SourceQuizAllTypes();
        var client = new FakeLlmChatClient(VariantAllTypesJson(), OkAuditJson(1, 2, 3, 4, 5));
        var reported = new List<LlmToolActivity>();

        var result = await new QuizVariantService(client).CreateVariant(
            new QuizVariantRequest(source),
            Settings,
            new CollectingProgress(reported));

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.ReasoningEffortsPerCall[1], Is.EqualTo(LlmReasoningEffort.Medium));
        Assert.That(client.ToolsPerCall[1], Is.Null);
        Assert.That(client.ProgressPerCall[1], Is.Null);
        Assert.That(
            reported.Select(activity => activity.DisplayText),
            Does.Contain(LlmGenerationStatuses.CheckingQuestions));
        Assert.That(client.UserPrompts[1], Does.Contain("\"type\":\"open-text\""));
        Assert.That(client.UserPrompts[1], Does.Contain("\"type\":\"single-choice\""));
        Assert.That(client.UserPrompts[1], Does.Contain("\"type\":\"multiple-choice\""));
        Assert.That(client.UserPrompts[1], Does.Contain("\"type\":\"order\""));
        Assert.That(client.UserPrompts[1], Does.Contain("\"type\":\"matching\""));
        Assert.That(client.UserPrompts[1], Does.Contain("\"source\""));
        Assert.That(client.UserPrompts[1], Does.Contain("Чему равно 2+2?"));
        Assert.That(client.UserPrompts[1], Does.Contain("Чему равно 3+3?"));
        Assert.That(result.Quiz.Questions.Select(question => question.Type), Is.EqualTo(new[]
        {
            QuestionType.OpenText,
            QuestionType.SingleChoice,
            QuestionType.MultipleChoice,
            QuestionType.Order,
            QuestionType.Matching
        }));
        Assert.That(result.Quiz.Questions.Select(question => question.Points), Is.EqualTo(AllTypesPoints));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(
            result.Quiz.Questions[1].Choices.Single(choice => choice.IsCorrect).Text,
            Is.EqualTo("3/6"));
        Assert.That(
            result.Quiz.Questions[2].Choices.Where(choice => choice.IsCorrect).Select(choice => choice.Text),
            Is.EqualTo((string[])["3*2", "2+4"]));
        Assert.That(result.Quiz.Questions[3].Choices[0].Text, Is.EqualTo("Открыть снимок"));
        Assert.That(result.Quiz.Questions[4].Choices[0].Text, Is.EqualTo("кисть"));
        Assert.That(result.Quiz.Questions[4].Choices[0].Match, Is.EqualTo("инструмент рисования"));
    }

    [Test]
    public async Task CreateVariant_ImageQuestionExcludedFromAuditPayloadAndPreservedVerbatim()
    {
        var imageQuestion = SingleChoice("Что на рисунке?", "Круг", "Квадрат", "Треугольник", "Овал", points: 1)
            with { ImageId = ImageId };
        var source = ReadyQuiz(
            OpenText("Чему равно 2+2?", "4", points: 1),
            imageQuestion);
        var client = new FakeLlmChatClient(OpenTextOnlyVariantJson(), OkAuditJson(1));

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("\"number\":1"));
        Assert.That(client.UserPrompts[1], Does.Not.Contain("\"number\":2"));
        Assert.That(client.UserPrompts[1], Does.Not.Contain("Что на рисунке?"));
        Assert.That(result.CopiedImageQuestions, Is.EqualTo(1));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(result.Quiz.Questions[1].Prompt, Is.EqualTo("Что на рисунке?"));
        Assert.That(result.Quiz.Questions[1].ImageId, Is.EqualTo(ImageId));
        Assert.That(result.Quiz.Questions[1].Id, Is.Not.EqualTo(imageQuestion.Id));
    }

    [Test]
    public async Task CreateVariant_AuditAttemptsToChangeOpenTextRuleMode_SourceRulePreserved()
    {
        var sourceRule = new OpenTextRule(OpenTextMode.Numeric, NumericTolerance: 0.01m);
        var source = ReadyQuiz(OpenText("Корень из 2 с точностью до сотых?", "1.41", sourceRule));
        var auditJson = FixedOpenTextAuditJson(
            1,
            "Что получится, если вычислить корень из 3 с точностью до сотых?",
            "1,73",
            """{ "mode": "text" }""");
        var client = new FakeLlmChatClient(
            OpenTextVariantJson("Корень из 3 с точностью до сотых?", "1,73"),
            auditJson);

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(client.UserPrompts[1], Does.Contain("\"mode\":\"numeric\""));
        Assert.That(
            result.Quiz.Questions[0].Prompt,
            Is.EqualTo("Что получится, если вычислить корень из 3 с точностью до сотых?"));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("1,73"));
        Assert.That(result.Quiz.Questions[0].OpenTextRule, Is.EqualTo(sourceRule));
    }

    [Test]
    public async Task CreateVariant_AuditRewritesRevertingToSource_RejectedForAllTypes()
    {
        var source = SourceQuizAllTypes();
        var client = new FakeLlmChatClient(VariantAllTypesJson(), RevertToSourceAuditJson());

        var result = await new QuizVariantService(client).CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(result.Quiz.Questions[0].Prompt, Is.EqualTo("Чему равно 3+3?"));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(result.Quiz.Questions[1].Prompt, Is.EqualTo("Какая дробь равна 1/2?"));
        Assert.That(
            result.Quiz.Questions[1].Choices.Single(choice => choice.IsCorrect).Text,
            Is.EqualTo("3/6"));
        Assert.That(result.Quiz.Questions[2].Prompt, Is.EqualTo("Отметь выражения, которые дают 6."));
        Assert.That(
            result.Quiz.Questions[2].Choices.Where(choice => choice.IsCorrect).Select(choice => choice.Text),
            Is.EqualTo((string[])["3*2", "2+4"]));
        Assert.That(result.Quiz.Questions[3].Prompt, Is.EqualTo("В каком порядке выполнить действия?"));
        Assert.That(
            result.Quiz.Questions[3].Choices.Select(choice => choice.Text),
            Is.EqualTo((string[])["Открыть снимок", "Выделить облака", "Инвертировать"]));
        Assert.That(result.Quiz.Questions[4].Choices[0].Text, Is.EqualTo("кисть"));
        Assert.That(result.Quiz.Questions[4].Choices[0].Match, Is.EqualTo("инструмент рисования"));
    }

    private static QuizContent SourceQuizAllTypes() => ReadyQuiz(
        OpenText("Чему равно 2+2?", "4", points: 2),
        SingleChoice("Какое равно 1/2?", "2/4", "1/3", "2/3", "3/4", points: 3),
        MultipleChoice(
            "Какие равны 6?",
            [("2*3", true), ("1+5", true), ("2+3", false), ("7-2", false)],
            points: 1),
        Order("Поставь шаги по порядку.", 4, "Открыть файл", "Выделить небо", "Инвертировать"),
        Matching(
            "Сопоставь каждое понятие с его значением.",
            2,
            ("слой", "стопка пикселей"),
            ("выделение", "область правки"),
            ("Invert", "меняет светлое и тёмное")));

    private static string VariantAllTypesJson() =>
        """
        {
          "title": "Дроби — вариант",
          "questions": [
            {
              "prompt": "Чему равно 3+3?",
              "type": "open-text",
              "acceptedAnswer": "6"
            },
            {
              "prompt": "Какая дробь равна 1/2?",
              "type": "single-choice",
              "choices": [
                { "text": "3/6", "isCorrect": true },
                { "text": "1/4", "isCorrect": false },
                { "text": "2/5", "isCorrect": false },
                { "text": "3/5", "isCorrect": false }
              ]
            },
            {
              "prompt": "Отметь выражения, которые дают 6.",
              "type": "multiple-choice",
              "choices": [
                { "text": "3*2", "isCorrect": true },
                { "text": "2+4", "isCorrect": true },
                { "text": "2+3", "isCorrect": false },
                { "text": "7-2", "isCorrect": false }
              ]
            },
            {
              "prompt": "В каком порядке выполнить действия?",
              "type": "order",
              "choices": [
                { "text": "Открыть снимок" },
                { "text": "Выделить облака" },
                { "text": "Инвертировать" }
              ]
            },
            {
              "prompt": "Сопоставь каждое понятие с его значением.",
              "type": "matching",
              "choices": [
                { "text": "кисть", "match": "инструмент рисования" },
                { "text": "выделение", "match": "область правки" },
                { "text": "Invert", "match": "меняет светлое и тёмное" }
              ]
            }
          ]
        }
        """;

    private static string RevertToSourceAuditJson() =>
        """
        {
          "results": [
            {
              "number": 1,
              "ok": false,
              "reason": "Revert to the source open question.",
              "prompt": "Чему равно 2+2?",
              "acceptedAnswer": "4"
            },
            {
              "number": 2,
              "ok": false,
              "reason": "Revert to the source single-choice question.",
              "prompt": "Какое равно 1/2?",
              "choices": [
                { "text": "2/4", "isCorrect": true },
                { "text": "1/3", "isCorrect": false },
                { "text": "2/3", "isCorrect": false },
                { "text": "3/4", "isCorrect": false }
              ]
            },
            {
              "number": 3,
              "ok": false,
              "reason": "Revert to the source correct set.",
              "prompt": "Отметь выражения, дающие шесть.",
              "choices": [
                { "text": "2*3", "isCorrect": true },
                { "text": "1+5", "isCorrect": true },
                { "text": "10-3", "isCorrect": false },
                { "text": "8/2", "isCorrect": false }
              ]
            },
            {
              "number": 4,
              "ok": false,
              "reason": "Revert to the source steps.",
              "prompt": "Собери последовательность действий.",
              "choices": [
                { "text": "Открыть файл" },
                { "text": "Выделить небо" },
                { "text": "Инвертировать" }
              ]
            },
            {
              "number": 5,
              "ok": false,
              "reason": "Revert to the source pairs.",
              "prompt": "Сопоставь каждое понятие с его значением.",
              "choices": [
                { "text": "слой", "match": "стопка пикселей" },
                { "text": "выделение", "match": "область правки" },
                { "text": "Invert", "match": "меняет светлое и тёмное" }
              ]
            }
          ]
        }
        """;

    private static QuizContent ReadyQuiz(params QuestionContent[] questions) =>
        new(Guid.NewGuid(), "Дроби", "AAAA2B", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, questions);

    private static QuestionContent OpenText(string prompt, string answer, OpenTextRule? rule = null, int points = 1) =>
        new(Guid.NewGuid(), prompt, QuestionType.OpenText, answer, [], points, OpenTextRule: rule);

    private static QuestionContent SingleChoice(
        string prompt,
        string correct,
        string wrong1,
        string wrong2,
        string wrong3,
        int points = 1) =>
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

    private static QuestionContent MultipleChoice(
        string prompt,
        (string Text, bool Correct)[] choices,
        int points = 1) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.MultipleChoice,
            string.Empty,
            choices.Select(choice => new ChoiceContent(Guid.NewGuid(), choice.Text, choice.Correct)).ToList(),
            points);

    private static QuestionContent Order(string prompt, int points, params string[] steps) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.Order,
            string.Empty,
            steps.Select(step => new ChoiceContent(Guid.NewGuid(), step, false)).ToList(),
            points);

    private static QuestionContent Matching(string prompt, int points, params (string Term, string Meaning)[] pairs) =>
        new(
            Guid.NewGuid(),
            prompt,
            QuestionType.Matching,
            string.Empty,
            pairs.Select(pair => new ChoiceContent(Guid.NewGuid(), pair.Term, false, pair.Meaning)).ToList(),
            points);

    private static string OpenTextOnlyVariantJson() => OpenTextVariantJson("Чему равно 5+1?", "6");

    private static string OpenTextVariantJson(string prompt, string answer) =>
        $$"""
        {
          "title": "Дроби — вариант",
          "questions": [
            {
              "prompt": "{{prompt}}",
              "type": "open-text",
              "acceptedAnswer": "{{answer}}"
            }
          ]
        }
        """;
}
