using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizRunAnalyticsTests
{
    [Test]
    public async Task GetReport_WithRunId_CountsOnlyThatRun()
    {
        var host = new QuizTestHarness();
        var analytics = new QuizAnalyticsService(host.Quizzes, host.Attempts, host.Images, host.Runs);
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, questionId, correctId, wrongId) = await CreateReadyQuizAsync(host);

        await SubmitAsync(host, code, questionId, correctId, "Ann");
        var firstRunId = host.Attempts.Items.Single().RunId;
        var secondRun = await runs.StartNewRun(quizId, "5 «Б»");
        await SubmitAsync(host, code, questionId, wrongId, "Bob");

        var firstReport = await analytics.GetReport(quizId, firstRunId);
        Assert.That(firstReport.SubmittedAttempts, Is.EqualTo(1));
        Assert.That(firstReport.Questions[0].CorrectCount, Is.EqualTo(1));

        var secondReport = await analytics.GetReport(quizId, secondRun.Id);
        Assert.That(secondReport.SubmittedAttempts, Is.EqualTo(1));
        Assert.That(secondReport.Questions[0].CorrectCount, Is.EqualTo(0));
    }

    [Test]
    public async Task GetReport_WithoutRunId_CountsAllRuns()
    {
        var host = new QuizTestHarness();
        var analytics = new QuizAnalyticsService(host.Quizzes, host.Attempts, host.Images, host.Runs);
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, questionId, correctId, wrongId) = await CreateReadyQuizAsync(host);

        await SubmitAsync(host, code, questionId, correctId, "Ann");
        await runs.StartNewRun(quizId, "5 «Б»");
        await SubmitAsync(host, code, questionId, wrongId, "Bob");

        var report = await analytics.GetReport(quizId);

        Assert.That(report.SubmittedAttempts, Is.EqualTo(2));
        Assert.That(report.Questions[0].CorrectCount, Is.EqualTo(1));
    }

    [Test]
    public async Task GetReport_MissingRun_ThrowsQuizNotFound()
    {
        var host = new QuizTestHarness();
        var analytics = new QuizAnalyticsService(host.Quizzes, host.Attempts, host.Images, host.Runs);
        var (quizId, _, _, _, _) = await CreateReadyQuizAsync(host);

        Assert.ThrowsAsync<QuizNotFoundException>(
            async () => await analytics.GetReport(quizId, Guid.NewGuid()));
    }

    [Test]
    public async Task GetReport_RunOfAnotherQuiz_ThrowsQuizNotFound()
    {
        var host = new QuizTestHarness();
        var analytics = new QuizAnalyticsService(host.Quizzes, host.Attempts, host.Images, host.Runs);
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, _, _, _, _) = await CreateReadyQuizAsync(host);
        var (otherQuizId, _, _, _, _) = await CreateReadyQuizAsync(host);
        var foreignRun = await runs.StartNewRun(otherQuizId, "Чужое");

        Assert.ThrowsAsync<QuizNotFoundException>(
            async () => await analytics.GetReport(quizId, foreignRun.Id));
    }

    private static async Task<(Guid QuizId, string Code, Guid QuestionId, Guid CorrectId, Guid WrongId)>
        CreateReadyQuizAsync(QuizTestHarness host)
    {
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var wrongId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Тест",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Столица?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(correctId, "Париж", true),
                        new ChoiceContent(wrongId, "Лондон", false)
                    ])
            ]));
        var content = await host.QuizService.GetById(quizId);
        return (quizId, content.Code, questionId, correctId, wrongId);
    }

    private static async Task SubmitAsync(
        QuizTestHarness host,
        string code,
        Guid questionId,
        Guid choiceId,
        string fullName)
    {
        var created = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest(fullName));
        await host.Taking.Grade(
            code,
            new QuizSubmission([new SubmittedAnswer(questionId, [choiceId], null)], created.AttemptId));
    }
}
