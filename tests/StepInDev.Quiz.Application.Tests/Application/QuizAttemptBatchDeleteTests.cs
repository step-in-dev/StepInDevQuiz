using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizAttemptBatchDeleteTests
{
    [Test]
    public async Task DeleteAttempts_DeletesBatchAndReturnsCount()
    {
        var host = new QuizTestHarness();
        var code = await CreateReadyQuizAsync(host);
        var ann = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        var bob = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Bob"));
        var cara = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Cara"));

        var deleted = await host.AttemptService.DeleteAttempts(
            [ann.AttemptId, bob.AttemptId, ann.AttemptId, Guid.NewGuid()]);

        Assert.That(deleted, Is.EqualTo(2));
        Assert.That(host.Attempts.Items.Select(attempt => attempt.Id),
            Is.EqualTo(new[] { cara.AttemptId }));
    }

    [Test]
    public void DeleteAttempts_EmptyOrEmptyGuid_Throws()
    {
        var host = new QuizTestHarness();

        Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await host.AttemptService.DeleteAttempts([]));
        Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await host.AttemptService.DeleteAttempts([Guid.Empty]));
    }

    [Test]
    public void DeleteAttempts_Null_Throws()
    {
        var host = new QuizTestHarness();

        Assert.ThrowsAsync<ArgumentNullException>(
            async () => await host.AttemptService.DeleteAttempts(null!));
    }

    private static async Task<string> CreateReadyQuizAsync(QuizTestHarness host)
    {
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Тест",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [new QuestionContent(Guid.NewGuid(), "Столица?", QuestionType.OpenText, "Париж", [])]));
        var content = await host.QuizService.GetById(quizId);
        return content.Code;
    }
}
