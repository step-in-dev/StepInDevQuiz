using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizAnalyticsOpenTextGroupingTests
{
    [Test]
    public async Task GetReport_GroupsNormalizedTextButDisplaysOriginal()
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
            [new QuestionContent(questionId, "Tree?", QuestionType.OpenText, "Paris", [])]));
        var content = await host.QuizService.GetById(quizId);
        await Submit(host, content.Code, questionId, "ёлка");
        await Submit(host, content.Code, questionId, "ёлка");
        await Submit(host, content.Code, questionId, "елка");

        var analytics = new QuizAnalyticsService(host.Quizzes, host.Attempts, host.Images, host.Runs);
        var open = (await analytics.GetReport(quizId)).Questions[0].OpenText;
        Assert.That(open, Is.Not.Null);
        Assert.That(open!.WrongAnswers, Has.Count.EqualTo(1));
        Assert.That(open.WrongAnswers[0].Count, Is.EqualTo(3));
        Assert.That(open.WrongAnswers[0].Text, Is.EqualTo("ёлка"));
        Assert.That(open.Input, Is.Null);
    }

    [Test]
    public async Task GetReport_ProgramOutputKeepsCaseAndOriginalWhitespace()
    {
        var host = new QuizTestHarness();
        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        var rule = new OpenTextRule(OpenTextMode.ProgramOutput, IgnoreWhitespace: true);
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Print?",
                    QuestionType.OpenText,
                    "False",
                    [],
                    OpenTextRule: rule)
            ]));
        var content = await host.QuizService.GetById(quizId);
        await Submit(host, content.Code, questionId, "True");
        await Submit(host, content.Code, questionId, "true");
        await Submit(host, content.Code, questionId, "[1, 2]");
        await Submit(host, content.Code, questionId, "[1,2]");

        var analytics = new QuizAnalyticsService(host.Quizzes, host.Attempts, host.Images, host.Runs);
        var open = (await analytics.GetReport(quizId)).Questions[0].OpenText;
        Assert.That(open, Is.Not.Null);
        Assert.That(open!.WrongAnswers.Select(item => item.Text), Does.Contain("True"));
        Assert.That(open.WrongAnswers.Select(item => item.Text), Does.Contain("true"));
        var grouped = open.WrongAnswers.Single(item => item.Text is "[1, 2]" or "[1,2]");
        Assert.That(grouped.Count, Is.EqualTo(2));
        Assert.That(grouped.Text, Is.EqualTo("[1, 2]"));
        Assert.That(open.Input, Is.EqualTo("multiline"));
    }

    [Test]
    public async Task GetReport_FormatsKeyWithToleranceAndExtras()
    {
        var host = new QuizTestHarness();
        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        var rule = new OpenTextRule(OpenTextMode.Numeric, NumericTolerance: 0.1m, AdditionalAcceptedAnswers: ["43"]);
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Open",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [new QuestionContent(questionId, "Value?", QuestionType.OpenText, "42", [], OpenTextRule: rule)]));
        var content = await host.QuizService.GetById(quizId);
        await Submit(host, content.Code, questionId, "50");

        var analytics = new QuizAnalyticsService(host.Quizzes, host.Attempts, host.Images, host.Runs);
        var open = (await analytics.GetReport(quizId)).Questions[0].OpenText;
        Assert.That(open!.AcceptedAnswer, Is.EqualTo("42 (± 0,1) (также: 43)"));
        Assert.That(open.Input, Is.EqualTo("numeric"));
    }

    [Test]
    public async Task GetReport_KeyIncludesAnswerPromotedAfterSubmission()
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
        await Submit(host, content.Code, questionId, "Париж");
        await host.AttemptService.AcceptOpenTextAnswerForQuiz(quizId, questionId, "Париж");

        var analytics = new QuizAnalyticsService(host.Quizzes, host.Attempts, host.Images, host.Runs);
        var open = (await analytics.GetReport(quizId)).Questions[0].OpenText;
        Assert.That(open!.AcceptedAnswer, Is.EqualTo("Paris (также: Париж)"));
    }

    private static async Task Submit(QuizTestHarness host, string code, Guid questionId, string text)
    {
        var created = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        await host.Taking.Grade(
            code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, text)], created.AttemptId));
    }
}
