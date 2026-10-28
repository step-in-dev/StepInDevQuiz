using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizVariantServiceTests
{
    private static readonly LlmSettings Settings = new("https://api.deepseek.com", "test-key", "deepseek-flash");
    private static readonly string ImageId = new string('a', QuizImage.IdLength);

    [Test]
    public async Task CreateVariant_ValidResponse_PreservesPointsOrderAndDiffers()
    {
        var source = ReadyQuiz(
            OpenText("Чему равно 2+2?", "4", points: 2),
            SingleChoice("Какое равно 1/2?", "2/4", "1/3", "2/3", "3/4", points: 3));
        var client = new FakeLlmChatClient(ValidVariantJson());
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(result.CopiedImageQuestions, Is.EqualTo(0));
        Assert.That(result.Quiz.Questions, Has.Count.EqualTo(2));
        Assert.That(result.Quiz.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(result.Quiz.Questions[0].Points, Is.EqualTo(2));
        Assert.That(result.Quiz.Questions[1].Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(result.Quiz.Questions[1].Points, Is.EqualTo(3));
        Assert.That(
            result.Quiz.Questions[1].Choices.Single(choice => choice.IsCorrect).Text,
            Is.EqualTo("3/6"));
        Assert.That(client.CallCount, Is.EqualTo(1));
        Assert.That(client.LastUserPrompt, Does.Contain("Rewrite each question"));
        Assert.That(client.LastSystemPrompt, Does.Contain("parallel variant"));
        Assert.That(client.LastSystemPrompt, Does.Contain("Do not include a points field"));
    }

    [Test]
    public async Task CreateVariant_ImageQuestion_CopiedUnchangedAndNotSentToModel()
    {
        var imageQuestion = SingleChoice("Что на рисунке?", "Круг", "Квадрат", "Треугольник", "Овал", points: 1)
            with { ImageId = ImageId };
        var source = ReadyQuiz(
            OpenText("Чему равно 2+2?", "4", points: 1),
            imageQuestion);
        var client = new FakeLlmChatClient(OpenTextOnlyVariantJson());
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(result.CopiedImageQuestions, Is.EqualTo(1));
        Assert.That(result.Quiz.Questions, Has.Count.EqualTo(2));
        Assert.That(result.Quiz.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(result.Quiz.Questions[1].Prompt, Is.EqualTo("Что на рисунке?"));
        Assert.That(result.Quiz.Questions[1].ImageId, Is.EqualTo(ImageId));
        Assert.That(result.Quiz.Questions[1].Id, Is.Not.EqualTo(imageQuestion.Id));
        Assert.That(client.LastUserPrompt, Does.Contain("Number of questions to rewrite: 1"));
        Assert.That(client.LastUserPrompt, Does.Not.Contain("Что на рисунке?"));
        Assert.That(client.LastUserPrompt, Does.Contain("Чему равно 2+2?"));
    }

    [Test]
    public async Task CreateVariant_SameAnswer_RepairsThenSucceeds()
    {
        var source = ReadyQuiz(OpenText("Чему равно 2+2?", "4"));
        var client = new FakeLlmChatClient(
            OpenTextVariantJson("Чему равно 3+1?", "4"),
            OpenTextVariantJson("Чему равно 5+1?", "6"));
        var service = new QuizVariantService(client);
        var progress = new List<LlmToolActivity>();

        var result = await service.CreateVariant(
            new QuizVariantRequest(source),
            Settings,
            new CollectingProgress(progress));

        Assert.That(result.Quiz.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(client.UserPrompts[1], Does.Contain("верный ответ совпадает"));
        Assert.That(progress.Any(item => item.DisplayText.Contains("исправить", StringComparison.OrdinalIgnoreCase)), Is.True);
        Assert.That(client.ToolsPerCall[1], Is.Null);
    }

    [Test]
    public void CreateVariant_RepairStillFails_ThrowsWithMessage()
    {
        var source = ReadyQuiz(OpenText("Чему равно 2+2?", "4"));
        var client = new FakeLlmChatClient(
            OpenTextVariantJson("Чему равно 3+1?", "4"),
            OpenTextVariantJson("Чему равно 5+0?", "4"));
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("верный ответ совпадает"));
        Assert.That(client.CallCount, Is.EqualTo(2));
    }

    [Test]
    public async Task CreateVariant_SingleChoiceSameAnswerAfterRepair_KeepsRewriteWhenPromptDiffers()
    {
        var source = ReadyQuiz(
            SingleChoice("Что такое слой?", "слой пикселей", "выделение", "фильтр", "кисть"));
        const string sameAnswerJson = """
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": "Слой в редакторе изображений — это…",
                  "type": "single-choice",
                  "choices": [
                    { "text": "слой пикселей", "isCorrect": true },
                    { "text": "только фон", "isCorrect": false },
                    { "text": "имя файла", "isCorrect": false },
                    { "text": "горячая клавиша", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(sameAnswerJson, sameAnswerJson);
        var service = new QuizVariantService(client);

        var result = await service.CreateVariant(new QuizVariantRequest(source), Settings);

        Assert.That(client.CallCount, Is.EqualTo(2));
        Assert.That(result.Quiz.Questions[0].Prompt, Is.EqualTo("Слой в редакторе изображений — это…"));
        Assert.That(
            result.Quiz.Questions[0].Choices.Single(choice => choice.IsCorrect).Text,
            Is.EqualTo("слой пикселей"));
    }

    [Test]
    public void CreateVariant_TypeMismatch_Throws()
    {
        var source = ReadyQuiz(OpenText("Чему равно 2+2?", "4"));
        const string wrongTypeJson = """
            {
              "title": "Вариант",
              "questions": [
                {
                  "prompt": "Какое равно половине?",
                  "type": "single-choice",
                  "choices": [
                    { "text": "3/6", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false },
                    { "text": "2/3", "isCorrect": false }
                  ]
                }
              ]
            }
            """;
        var client = new FakeLlmChatClient(wrongTypeJson, wrongTypeJson);
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("open-text"));
    }

    [Test]
    public void CreateVariant_WrongQuestionCount_Throws()
    {
        var source = ReadyQuiz(
            OpenText("Чему равно 2+2?", "4"),
            OpenText("Чему равно 3+3?", "6"));
        var client = new FakeLlmChatClient(
            OpenTextOnlyVariantJson(),
            OpenTextOnlyVariantJson());
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("ровно 2"));
    }

    [Test]
    public void CreateVariant_SourceNotReady_ThrowsWithoutCallingLlm()
    {
        var source = ReadyQuiz(new QuestionContent(
            Guid.NewGuid(),
            string.Empty,
            QuestionType.OpenText,
            "4",
            []));
        var client = new FakeLlmChatClient(OpenTextOnlyVariantJson());
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("пустая формулировка"));
        Assert.That(client.CallCount, Is.EqualTo(0));
    }

    [Test]
    public void CreateVariant_AllImageQuestions_ThrowsWithoutCallingLlm()
    {
        var source = ReadyQuiz(
            SingleChoice("Что на рисунке?", "Круг", "Квадрат", "Треугольник", "Овал") with { ImageId = ImageId });
        var client = new FakeLlmChatClient(ValidVariantJson());
        var service = new QuizVariantService(client);

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), Settings));

        Assert.That(ex!.Message, Does.Contain("изображение"));
        Assert.That(client.CallCount, Is.EqualTo(0));
    }

    [Test]
    public void CreateVariant_UnconfiguredSettings_Throws()
    {
        var source = ReadyQuiz(OpenText("Чему равно 2+2?", "4"));
        var service = new QuizVariantService(new FakeLlmChatClient(OpenTextOnlyVariantJson()));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.CreateVariant(new QuizVariantRequest(source), LlmSettings.Empty));

        Assert.That(ex!.Message, Does.Contain("настройках"));
    }

    private static QuizContent ReadyQuiz(params QuestionContent[] questions)
    {
        return new QuizContent(
            Guid.NewGuid(),
            "Дроби",
            "AAAA2B",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            questions);
    }

    private static QuestionContent OpenText(string prompt, string answer, int points = 1) =>
        new(Guid.NewGuid(), prompt, QuestionType.OpenText, answer, [], points);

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

    private static string ValidVariantJson() =>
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
              "prompt": "Какое равно одной трети?",
              "type": "single-choice",
              "choices": [
                { "text": "3/6", "isCorrect": true },
                { "text": "1/4", "isCorrect": false },
                { "text": "2/5", "isCorrect": false },
                { "text": "3/5", "isCorrect": false }
              ]
            }
          ]
        }
        """;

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

    private sealed class FakeLlmChatClient : ILlmChatClient
    {
        private readonly Queue<string> _responses;

        public FakeLlmChatClient(params string[] responses)
        {
            Assert.That(responses, Is.Not.Empty);
            _responses = new Queue<string>(responses);
        }

        public int CallCount { get; private set; }

        public string LastSystemPrompt { get; private set; } = string.Empty;

        public string LastUserPrompt { get; private set; } = string.Empty;

        public List<string> UserPrompts { get; } = [];

        public List<ILlmToolSession?> ToolsPerCall { get; } = [];

        public Task<string> CompleteJsonAsync(
            string systemPrompt,
            string userPrompt,
            LlmSettings settings,
            ILlmToolSession? tools = null,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastSystemPrompt = systemPrompt;
            LastUserPrompt = userPrompt;
            UserPrompts.Add(userPrompt);
            ToolsPerCall.Add(tools);
            Assert.That(systemPrompt, Does.Contain("json"));

            if (_responses.Count == 0)
            {
                Assert.Fail("FakeLlmChatClient has no more responses.");
            }

            return Task.FromResult(_responses.Dequeue());
        }
    }

    private sealed class CollectingProgress(List<LlmToolActivity> items) : IProgress<LlmToolActivity>
    {
        public void Report(LlmToolActivity value) => items.Add(value);
    }
}
