using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizAttemptRegradeTests
{
    [Test]
    public async Task Override_AwardsFullAndPartialCreditAndRevertRestoresAuto()
    {
        var host = new QuizTestHarness();
        var (_, questionId, attemptId) = await SeedSubmittedOpenText(host, "Paris", "Lyon", points: 3);

        var full = await host.AttemptService.OverrideQuestionGrade(attemptId, questionId, 3);
        Assert.That(full.Correct, Is.EqualTo(3));
        Assert.That(full.Total, Is.EqualTo(3));

        var partial = await host.AttemptService.OverrideQuestionGrade(attemptId, questionId, 1);
        Assert.That(partial.Correct, Is.EqualTo(1));

        var reverted = await host.AttemptService.OverrideQuestionGrade(attemptId, questionId, null);
        Assert.That(reverted.Correct, Is.EqualTo(0));

        var detail = await host.AttemptService.GetDetail(attemptId);
        var grade = JsonSerializer.Deserialize(detail.GradeJson!, QuizSnapshotJsonContext.Default.QuizGrade)!;
        Assert.That(grade.Questions[0].IsManualOverride, Is.Null);
        Assert.That(grade.Questions[0].AutoEarnedPoints, Is.Null);
        Assert.That(grade.Questions[0].EarnedPoints, Is.EqualTo(0));
    }

    [Test]
    public async Task Override_RejectsOpenedAttempt()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();
        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            fixture.Attempts.OverrideQuestionGrade(fixture.AttemptId, fixture.QuestionId, 1));
        Assert.That(ex!.Message, Does.Contain("завершённую попытку"));
    }

    [Test]
    public async Task AcceptOpenTextAnswer_RegradesOnlyTargetQuestionAndLeavesSnapshot()
    {
        var host = new QuizTestHarness();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(firstId, "Capital?", QuestionType.OpenText, "Paris", []),
                new QuestionContent(secondId, "Color?", QuestionType.OpenText, "Blue", [])
            ]));
        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        await host.Taking.Grade(
            content.Code,
            new QuizSubmission(
                [
                    new SubmittedAnswer(firstId, null, "Paris "),
                    new SubmittedAnswer(secondId, null, "Red")
                ],
                created.AttemptId));

        var before = await host.AttemptService.GetDetail(created.AttemptId);
        var result = await host.AttemptService.AcceptOpenTextAnswerForQuiz(quizId, secondId, "Red");
        Assert.That(result.AddedToQuiz, Is.True);
        Assert.That(result.RegradedAttemptsCount, Is.EqualTo(1));

        var loaded = await host.QuizService.GetById(quizId);
        Assert.That(loaded.Questions.Single(item => item.Id == secondId).OpenTextRule, Is.Not.Null);
        Assert.That(
            loaded.Questions.Single(item => item.Id == secondId).OpenTextRule!.AdditionalAcceptedAnswers,
            Does.Contain("Red"));

        var after = await host.AttemptService.GetDetail(created.AttemptId);
        Assert.That(after.AnswersJson, Is.EqualTo(before.AnswersJson));
        Assert.That(after.QuizSnapshotJson, Is.EqualTo(before.QuizSnapshotJson));
        var grade = JsonSerializer.Deserialize(after.GradeJson!, QuizSnapshotJsonContext.Default.QuizGrade)!;
        Assert.That(grade.Questions.Single(item => item.QuestionId == firstId).IsCorrect, Is.True);
        Assert.That(grade.Questions.Single(item => item.QuestionId == secondId).IsCorrect, Is.True);
        Assert.That(grade.Correct, Is.EqualTo(2));

        var listed = await host.AttemptService.ListByQuizId(quizId);
        Assert.That(listed[0].Correct, Is.EqualTo(2));

        var analytics = new QuizAnalyticsService(host.Quizzes, host.Attempts, host.Images);
        var report = await analytics.GetReport(quizId);
        Assert.That(report.Questions.Single(item => item.QuestionId == secondId).CorrectCount, Is.EqualTo(1));
    }

    [Test]
    public async Task Override_ReportsOtherMatchingWrongCount()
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
            [new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])]));
        var content = await host.QuizService.GetById(quizId);
        var first = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        await host.Taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, "Lyon")], first.AttemptId));
        var second = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Bob"));
        await host.Taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, " Lyon ")], second.AttemptId));

        var result = await host.AttemptService.OverrideQuestionGrade(first.AttemptId, questionId, 1);
        Assert.That(result.OtherMatchingWrongCount, Is.EqualTo(1));
    }

    private static async Task<(Guid QuizId, Guid QuestionId, Guid AttemptId)> SeedSubmittedOpenText(
        QuizTestHarness host,
        string accepted,
        string submitted,
        int points)
    {
        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [new QuestionContent(questionId, "Capital?", QuestionType.OpenText, accepted, [], points)]));
        var content = await host.QuizService.GetById(quizId);
        var created = await host.AttemptService.CreateAttempt(content.Code, new CreateAttemptRequest("Ann"));
        await host.Taking.Grade(
            content.Code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, submitted)], created.AttemptId));
        return (quizId, questionId, created.AttemptId);
    }
}
