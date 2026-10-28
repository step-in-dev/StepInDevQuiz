using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class QuizVariantSqliteTests
{
    private static readonly LlmSettings Settings = new("https://api.deepseek.com", "test-key", "deepseek-flash");

    [Test]
    public async Task CreateVariant_ThenSave_PersistsOnSqliteWithSharedImage()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        Guid sourceId;
        Guid variantId;
        string imageId;
        string sourceCode;

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var images = new EfQuizImageRepository(db);
            var quizzes = new EfQuizRepository(db);
            var service = new QuizService(quizzes, images, time);

            var image = QuizImage.Create(TestImages.TinyPng, time.UtcNow);
            await images.AddIfMissing(image);
            imageId = image.Id;

            sourceId = await service.Create();
            var created = await service.GetById(sourceId);
            sourceCode = created.Code;
            await service.Save(created with
            {
                Title = "Урок 01. Первые шаги",
                OverrideTakingSettings = true,
                CollectStudentInfo = false,
                TimeLimitMinutes = 15,
                Questions =
                [
                    new QuestionContent(
                        Guid.NewGuid(),
                        "Чему равно 2+2?",
                        QuestionType.OpenText,
                        "4",
                        [],
                        Points: 2),
                    new QuestionContent(
                        Guid.NewGuid(),
                        "Что такое слой?",
                        QuestionType.SingleChoice,
                        string.Empty,
                        [
                            new ChoiceContent(Guid.NewGuid(), "слой пикселей", true),
                            new ChoiceContent(Guid.NewGuid(), "выделение", false),
                            new ChoiceContent(Guid.NewGuid(), "фильтр", false),
                            new ChoiceContent(Guid.NewGuid(), "кисть", false)
                        ],
                        Points: 1),
                    new QuestionContent(
                        Guid.NewGuid(),
                        "Что на рисунке?",
                        QuestionType.SingleChoice,
                        string.Empty,
                        [
                            new ChoiceContent(Guid.NewGuid(), "Круг", true),
                            new ChoiceContent(Guid.NewGuid(), "Квадрат", false),
                            new ChoiceContent(Guid.NewGuid(), "Треугольник", false),
                            new ChoiceContent(Guid.NewGuid(), "Овал", false)
                        ],
                        Points: 1,
                        ImageId: imageId)
                ]
            });
        }

        QuizVariantResult result;
        await using (var db = new SqliteQuizDbContext(options))
        {
            var images = new EfQuizImageRepository(db);
            var quizzes = new EfQuizRepository(db);
            var service = new QuizService(quizzes, images, time);
            var source = await service.GetById(sourceId);
            var library = await service.ListLibrary();
            var titles = library
                .Where(entry => entry.FolderId is null)
                .Select(entry => entry.Title)
                .ToList();

            // First response: same stem on Q2 → repair. Second: new stem, same correct option (allowed after repair).
            var client = new FakeLlmChatClient(
                """
                {
                  "title": "ignored",
                  "questions": [
                    {
                      "prompt": "Чему равно 3+3?",
                      "type": "open-text",
                      "acceptedAnswer": "6"
                    },
                    {
                      "prompt": "Что такое слой?",
                      "type": "single-choice",
                      "choices": [
                        { "text": "слой пикселей", "isCorrect": true },
                        { "text": "выделение", "isCorrect": false },
                        { "text": "фильтр", "isCorrect": false },
                        { "text": "кисть", "isCorrect": false }
                      ]
                    }
                  ]
                }
                """,
                """
                {
                  "title": "ignored",
                  "questions": [
                    {
                      "prompt": "Чему равно 5+1?",
                      "type": "open-text",
                      "acceptedAnswer": "6"
                    },
                    {
                      "prompt": "Слой в редакторе — это…",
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
                """);

            var variantService = new QuizVariantService(client);
            result = await variantService.CreateVariant(new QuizVariantRequest(source), Settings);

            Assert.That(
                result.Quiz.Questions.Select(question => question.Id)
                    .Intersect(source.Questions.Select(question => question.Id)),
                Is.Empty);

            var title = QuizVariantTitle.Next(source.Title, titles);
            variantId = await service.Create();
            var blank = await service.GetById(variantId);
            await service.Save(blank with
            {
                Title = title,
                Questions = result.Quiz.Questions,
                OverrideTakingSettings = source.OverrideTakingSettings,
                CollectStudentInfo = source.CollectStudentInfo,
                TimeLimitMinutes = source.TimeLimitMinutes
            });
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var service = new QuizService(new EfQuizRepository(db), new EfQuizImageRepository(db), time);
            var loaded = await service.GetById(variantId);
            var source = await service.GetById(sourceId);

            Assert.That(loaded.Title, Is.EqualTo("Урок 01. Первые шаги — вариант 2"));
            Assert.That(loaded.Code, Is.Not.EqualTo(sourceCode));
            Assert.That(loaded.OverrideTakingSettings, Is.True);
            Assert.That(loaded.CollectStudentInfo, Is.False);
            Assert.That(loaded.TimeLimitMinutes, Is.EqualTo(15));
            Assert.That(loaded.Questions, Has.Count.EqualTo(3));
            Assert.That(loaded.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
            Assert.That(loaded.Questions[0].AcceptedAnswer, Is.EqualTo("6"));
            Assert.That(loaded.Questions[0].Points, Is.EqualTo(2));
            Assert.That(loaded.Questions[1].Type, Is.EqualTo(QuestionType.SingleChoice));
            Assert.That(loaded.Questions[1].Prompt, Is.EqualTo("Слой в редакторе — это…"));
            Assert.That(loaded.Questions[2].ImageId, Is.EqualTo(imageId));
            Assert.That(loaded.Questions[2].Prompt, Is.EqualTo("Что на рисунке?"));
            Assert.That(loaded.Questions[2].Id, Is.Not.EqualTo(source.Questions[2].Id));
            Assert.That(result.CopiedImageQuestions, Is.EqualTo(1));
            Assert.That(await new EfQuizImageRepository(db).Exists(imageId), Is.True);
        }
    }

    private sealed class FakeLlmChatClient : ILlmChatClient
    {
        private readonly Queue<string> _responses;

        public FakeLlmChatClient(params string[] responses)
        {
            Assert.That(responses, Is.Not.Empty);
            _responses = new Queue<string>(responses);
        }

        public Task<string> CompleteJsonAsync(
            string systemPrompt,
            string userPrompt,
            LlmSettings settings,
            ILlmToolSession? tools = null,
            CancellationToken cancellationToken = default)
        {
            if (_responses.Count == 0)
            {
                Assert.Fail("FakeLlmChatClient has no more responses.");
            }

            return Task.FromResult(_responses.Dequeue());
        }
    }
}
