using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Support;

internal sealed class QuizTestHarness
{
    public QuizTestHarness(DateTimeOffset? now = null)
    {
        Time = new StubTimeProvider(now ?? new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        Quizzes = new FakeQuizRepository();
        Attempts = new FakeQuizAttemptRepository();
        Runs = new FakeQuizRunRepository(Attempts);
        Images = new FakeQuizImageRepository();
        QuizService = new QuizService(
            Quizzes,
            Images,
            new FakeMarkScaleRepository(),
            new FakeNewQuizDefaultsStore(),
            Time);
        AttemptService = new QuizAttemptService(Quizzes, Attempts, Runs, Time);
        Taking = new QuizTakingService(Quizzes, Images, AttemptService);
    }

    public StubTimeProvider Time { get; }

    public FakeQuizRepository Quizzes { get; }

    public FakeQuizAttemptRepository Attempts { get; }

    public FakeQuizRunRepository Runs { get; }

    public FakeQuizImageRepository Images { get; }

    public QuizService QuizService { get; }

    public QuizAttemptService AttemptService { get; }

    public QuizTakingService Taking { get; }

    public static async Task<ProgressFixture> CreateControlOpenText()
    {
        var host = new QuizTestHarness();
        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));

        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(
            content.Code,
            new CreateAttemptRequest("Ann"));
        return new ProgressFixture(
            host.Taking,
            host.AttemptService,
            host.Attempts,
            content.Code,
            quizId,
            questionId,
            created.AttemptId);
    }
}

internal sealed record ProgressFixture(
    QuizTakingService Taking,
    QuizAttemptService Attempts,
    FakeQuizAttemptRepository Store,
    string Code,
    Guid QuizId,
    Guid QuestionId,
    Guid AttemptId);
