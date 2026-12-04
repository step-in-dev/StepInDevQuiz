using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

internal static class ArithmeticQuizSeed
{
    public static async Task<SeededQuiz> Create(
        IServiceProvider services,
        QuizMode mode = QuizMode.Control)
    {
        await using var scope = services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var id = await quizService.Create();
        var existing = await quizService.GetById(id);
        var now = DateTimeOffset.UtcNow;
        await quizService.Save(new QuizContent(
            id,
            "Arithmetic",
            existing.Code,
            now,
            now,
            [
                new QuestionContent(
                    questionId,
                    "What is 2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(correctId, "4", true),
                        new ChoiceContent(otherId, "5", false)
                    ])
            ],
            Mode: mode));

        return new SeededQuiz(id, existing.Code, questionId, correctId);
    }

    public static async Task<SeededQuiz> CreateTwoQuestionControl(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var firstQuestionId = Guid.NewGuid();
        var firstCorrectId = Guid.NewGuid();
        var secondQuestionId = Guid.NewGuid();
        var secondCorrectId = Guid.NewGuid();
        var id = await quizService.Create();
        var existing = await quizService.GetById(id);
        var now = DateTimeOffset.UtcNow;
        await quizService.Save(new QuizContent(
            id,
            "Arithmetic",
            existing.Code,
            now,
            now,
            [
                new QuestionContent(
                    firstQuestionId,
                    "What is 2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(firstCorrectId, "4", true),
                        new ChoiceContent(Guid.NewGuid(), "5", false)
                    ]),
                new QuestionContent(
                    secondQuestionId,
                    "What is 3 + 3?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(secondCorrectId, "6", true),
                        new ChoiceContent(Guid.NewGuid(), "7", false)
                    ])
            ],
            Mode: QuizMode.Control,
            QuestionShuffle: QuestionShuffle.None));

        return new SeededQuiz(id, existing.Code, firstQuestionId, firstCorrectId);
    }

    internal sealed record SeededQuiz(Guid QuizId, string Code, Guid QuestionId, Guid CorrectId);
}
