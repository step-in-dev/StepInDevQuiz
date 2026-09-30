using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizGenerationServiceTests
{
    private static readonly LlmSettings Settings = new("https://api.deepseek.com", "test-key", "deepseek-flash");

    [Test]
    public async Task Generate_MapsAllQuestionTypesAndAssignsIds()
    {
        const string json = """
            {
              "title": "Fractions",
              "questions": [
                {
                  "prompt": "Which equals one half?",
                  "type": "single-choice",
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Select equivalent fractions.",
                  "type": "multiple-choice",
                  "choices": [
                    { "text": "2/4", "isCorrect": true },
                    { "text": "3/6", "isCorrect": true },
                    { "text": "1/3", "isCorrect": false }
                  ]
                },
                {
                  "prompt": "Name a fraction equal to 1/2.",
                  "type": "open-text",
                  "acceptedAnswer": "2/4"
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var generated = await service.Generate(new QuizGenerationRequest("Year 7 fractions", 3), Settings);

        Assert.That(generated.Title, Is.EqualTo("Fractions"));
        Assert.That(generated.Questions, Has.Count.EqualTo(3));
        Assert.That(generated.Questions[0].Id, Is.Not.EqualTo(Guid.Empty));
        Assert.That(generated.Questions[0].Type, Is.EqualTo(QuestionType.SingleChoice));
        Assert.That(generated.Questions[0].Choices, Has.Count.EqualTo(2));
        Assert.That(generated.Questions[0].Choices[0].IsCorrect, Is.True);
        Assert.That(generated.Questions[0].Choices[0].Id, Is.Not.EqualTo(Guid.Empty));
        Assert.That(generated.Questions[1].Type, Is.EqualTo(QuestionType.MultipleChoice));
        Assert.That(generated.Questions[1].Choices.Count(choice => choice.IsCorrect), Is.EqualTo(2));
        Assert.That(generated.Questions[2].Type, Is.EqualTo(QuestionType.OpenText));
        Assert.That(generated.Questions[2].AcceptedAnswer, Is.EqualTo("2/4"));
        Assert.That(generated.Questions[2].Choices, Is.Empty);
    }

    [Test]
    public async Task Generate_AcceptsMarkdownFencedJson()
    {
        const string json = """
            ```json
            {
              "title": "Capitals",
              "questions": [
                {
                  "prompt": "Capital of France?",
                  "type": "open-text",
                  "acceptedAnswer": "Paris"
                }
              ]
            }
            ```
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var generated = await service.Generate(new QuizGenerationRequest("Geography", 1), Settings);

        Assert.That(generated.Title, Is.EqualTo("Capitals"));
        Assert.That(generated.Questions, Has.Count.EqualTo(1));
        Assert.That(generated.Questions[0].Prompt, Is.EqualTo("Capital of France?"));
    }

    [Test]
    public void Generate_RejectsUnsupportedQuestionType()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                { "prompt": "Match these", "type": "matching", "choices": [] }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(new QuizGenerationRequest("Match", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("unsupported type"));
    }

    [Test]
    public void Generate_RejectsSingleChoiceWithTwoCorrectAnswers()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                {
                  "prompt": "Pick one",
                  "type": "single-choice",
                  "choices": [
                    { "text": "A", "isCorrect": true },
                    { "text": "B", "isCorrect": true }
                  ]
                }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(new QuizGenerationRequest("One", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("exactly one correct choice"));
    }

    [Test]
    public void Generate_RejectsOpenTextWithoutAcceptedAnswer()
    {
        const string json = """
            {
              "title": "Bad",
              "questions": [
                { "prompt": "Explain gravity", "type": "open-text" }
              ]
            }
            """;
        var service = new QuizGenerationService(new FakeLlmChatClient(json));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(new QuizGenerationRequest("Science", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("accepted answer"));
    }

    [Test]
    public void Generate_RejectsEmptyModelContent()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient("   "));

        var ex = Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(new QuizGenerationRequest("Anything", 1), Settings));
        Assert.That(ex!.Message, Does.Contain("empty"));
    }

    [Test]
    public void Generate_RejectsEmptyPrompt()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient("{}"));

        Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(new QuizGenerationRequest("  ", 1), Settings));
    }

    [Test]
    public void Generate_RejectsMissingSettings()
    {
        var service = new QuizGenerationService(new FakeLlmChatClient("{}"));

        Assert.ThrowsAsync<QuizGenerationException>(() =>
            service.Generate(new QuizGenerationRequest("Fractions", 1), LlmSettings.Empty));
    }

    [Test]
    public void ClampQuestionCount_DefaultsAndCaps()
    {
        Assert.That(QuizGenerationService.ClampQuestionCount(0), Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
        Assert.That(QuizGenerationService.ClampQuestionCount(-3), Is.EqualTo(QuizGenerationService.DefaultQuestionCount));
        Assert.That(QuizGenerationService.ClampQuestionCount(1), Is.EqualTo(1));
        Assert.That(QuizGenerationService.ClampQuestionCount(30), Is.EqualTo(30));
        Assert.That(QuizGenerationService.ClampQuestionCount(99), Is.EqualTo(30));
    }

    private sealed class FakeLlmChatClient : ILlmChatClient
    {
        private readonly string _content;

        public FakeLlmChatClient(string content)
        {
            _content = content;
        }

        public Task<string> CompleteJsonAsync(
            string systemPrompt,
            string userPrompt,
            LlmSettings settings,
            CancellationToken cancellationToken = default)
        {
            Assert.That(systemPrompt, Does.Contain("json"));
            Assert.That(userPrompt, Does.Contain("quiz"));
            return Task.FromResult(_content);
        }
    }
}
