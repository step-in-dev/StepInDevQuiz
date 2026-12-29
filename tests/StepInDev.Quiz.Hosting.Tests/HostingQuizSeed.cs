using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Hosting.Tests;

internal static class HostingQuizSeed
{
    private const string OnePixelPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    internal sealed record SeededArithmeticQuiz(Guid QuizId, Guid QuestionId, Guid CorrectId, Guid WrongId);

    internal sealed record SeededImageQuiz(Guid QuizId, string Code, Guid QuestionId, string ImageId);

    internal sealed record SeededSubmittedAttempt(
        Guid QuizId,
        Guid RunId,
        DateTimeOffset At,
        QuizSnapshot Snapshot,
        QuizSubmission Submission,
        QuizGrade Grade,
        string FullName = "Student");

    public static async Task<SeededArithmeticQuiz> ArithmeticQuizAsync(IServiceProvider services)
    {
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        await using var scope = services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var quizId = await quizService.Create();
        var existing = await quizService.GetById(quizId);
        var now = DateTimeOffset.UtcNow;
        await quizService.Save(new QuizContent(
            quizId,
            "Арифметика",
            existing.Code,
            now,
            now,
            [
                new QuestionContent(
                    questionId,
                    "2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(correctId, "4", true),
                        new ChoiceContent(wrongId, "5", false)
                    ])
            ]));
        return new SeededArithmeticQuiz(quizId, questionId, correctId, wrongId);
    }

    public static async Task<SeededImageQuiz> QuizWithImageAsync(
        IServiceProvider services,
        QuizMode mode = QuizMode.Control)
    {
        var questionId = Guid.NewGuid();
        await using var scope = services.CreateAsyncScope();
        var quizService = scope.ServiceProvider.GetRequiredService<IQuizService>();
        var images = scope.ServiceProvider.GetRequiredService<IQuizImageService>();
        var stored = await images.Store(Convert.FromBase64String(OnePixelPngBase64));
        var quizId = await quizService.Create();
        var existing = await quizService.GetById(quizId);
        var now = DateTimeOffset.UtcNow;
        await quizService.Save(new QuizContent(
            quizId,
            "Рисунок",
            existing.Code,
            now,
            now,
            [
                new QuestionContent(
                    questionId,
                    "Что изображено?",
                    QuestionType.OpenText,
                    "точка",
                    [],
                    ImageId: stored.Id)
            ],
            Mode: mode));
        return new SeededImageQuiz(quizId, existing.Code, questionId, stored.Id);
    }

    public static async Task<Guid> SubmittedQuizAsync(
        IServiceProvider services,
        string fullName = "Hidden Student")
    {
        var quiz = await ArithmeticQuizAsync(services);
        await using var scope = services.CreateAsyncScope();
        var quizzes = scope.ServiceProvider.GetRequiredService<IQuizRepository>();
        var attempts = scope.ServiceProvider.GetRequiredService<IQuizAttemptRepository>();
        var runs = scope.ServiceProvider.GetRequiredService<IQuizRunRepository>();
        var loaded = await quizzes.GetById(quiz.QuizId) ?? throw new InvalidOperationException();
        var snapshot = QuizSnapshotBuilder.FromQuiz(loaded);
        var now = DateTimeOffset.UtcNow;
        var runId = (await runs.EnsureActiveRun(quiz.QuizId, now)).Id;
        await AddSubmittedAttemptAsync(
            attempts,
            new SeededSubmittedAttempt(
                quiz.QuizId,
                runId,
                now,
                snapshot,
                new QuizSubmission([new SubmittedAnswer(quiz.QuestionId, [quiz.CorrectId], null)]),
                new QuizGrade(1, 1, [new QuestionGrade(quiz.QuestionId, true)]),
                fullName));
        return quiz.QuizId;
    }

    public static async Task AddSubmittedAttemptAsync(
        IQuizAttemptRepository attempts,
        SeededSubmittedAttempt seed)
    {
        var attempt = QuizAttempt.Open(seed.QuizId, seed.FullName, seed.At);
        attempt.AssignRun(seed.RunId);
        attempt.Submit(new QuizAttemptProgress(
            seed.Grade.Correct,
            seed.Grade.Total,
            JsonSerializer.Serialize(seed.Submission, QuizSnapshotJsonContext.Default.QuizSubmission),
            JsonSerializer.Serialize(seed.Grade, QuizSnapshotJsonContext.Default.QuizGrade),
            JsonSerializer.Serialize(seed.Snapshot, QuizSnapshotJsonContext.Default.QuizSnapshot),
            seed.At.AddSeconds(30)));
        await attempts.Add(attempt);
    }
}
