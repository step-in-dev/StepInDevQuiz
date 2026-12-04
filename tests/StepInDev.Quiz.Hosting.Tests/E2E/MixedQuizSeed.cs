using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

internal static class MixedQuizSeed
{
    internal const string SingleCorrect = "Точка";
    internal const string MultipleFirst = "2";
    internal const string MultipleSecond = "4";
    internal const string OpenAnswer = "Париж";

    internal static readonly string[] OrderSteps = ["Начало", "Середина", "Конец"];

    internal static readonly (string Term, string Meaning)[] MatchingPairs =
    [
        ("яблоко", "фрукт"),
        ("морковь", "овощ"),
        ("роза", "цветок")
    ];

    public static async Task<SeededQuiz> Create(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var images = scope.ServiceProvider.GetRequiredService<IQuizImageService>();
        var stored = await images.Store(Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
        var id = await quizService.Create();
        var existing = await quizService.GetById(id);
        var now = DateTimeOffset.UtcNow;
        await quizService.Save(new QuizContent(
            id,
            "Смешанный",
            existing.Code,
            now,
            now,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Что изображено?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), SingleCorrect, true),
                        new ChoiceContent(Guid.NewGuid(), "Линия", false)
                    ],
                    ImageId: stored.Id),
                new QuestionContent(
                    Guid.NewGuid(),
                    "Какие чётные числа?",
                    QuestionType.MultipleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), MultipleFirst, true),
                        new ChoiceContent(Guid.NewGuid(), "3", false),
                        new ChoiceContent(Guid.NewGuid(), MultipleSecond, true)
                    ]),
                new QuestionContent(
                    Guid.NewGuid(),
                    "Столица Франции?",
                    QuestionType.OpenText,
                    OpenAnswer,
                    []),
                new QuestionContent(
                    Guid.NewGuid(),
                    "Расставьте шаги по порядку",
                    QuestionType.Order,
                    string.Empty,
                    OrderSteps.Select(step => new ChoiceContent(Guid.NewGuid(), step, false)).ToArray()),
                new QuestionContent(
                    Guid.NewGuid(),
                    "Соотнесите пары",
                    QuestionType.Matching,
                    string.Empty,
                    MatchingPairs
                        .Select(pair => new ChoiceContent(Guid.NewGuid(), pair.Term, false, pair.Meaning))
                        .ToArray())
            ],
            Mode: QuizMode.Control,
            QuestionShuffle: QuestionShuffle.None));

        return new SeededQuiz(id, existing.Code);
    }

    internal sealed record SeededQuiz(Guid QuizId, string Code);
}
