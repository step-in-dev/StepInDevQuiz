using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizAttemptProgressTests
{
    [Test]
    public async Task SaveProgress_PersistsTrimmedAnswersSnapshotScoreAndFocusLoss()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "  Paris  ")],
                fixture.AttemptId,
                FocusLossCount: 4));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].SubmittedAt, Is.Null);
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].Total, Is.EqualTo(1));
        Assert.That(listed[0].FocusLossCount, Is.EqualTo(4));
        Assert.That(listed[0].ClientIpAddress, Is.Null);
        Assert.That(listed[0].ProgressUpdatedAt, Is.Not.Null);

        var detail = await fixture.Attempts.GetDetail(fixture.AttemptId);
        Assert.That(detail.AnswersJson, Does.Contain("\"text\":\"Paris\""));
        Assert.That(detail.AnswersJson, Does.Not.Contain("  Paris  "));
        Assert.That(detail.AnswersJson, Does.Contain("\"focusLossCount\":4"));
        Assert.That(detail.GradeJson, Does.Contain("\"correct\":1"));
        Assert.That(detail.QuizSnapshotJson, Does.Contain("Open"));
        Assert.That(detail.QuizSnapshotJson, Does.Contain(fixture.QuestionId.ToString()));
    }

    [Test]
    public async Task SaveProgress_PersistsClientIpAddress()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId),
            clientIpAddress: "192.168.1.42");

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("192.168.1.42"));
    }

    [Test]
    public async Task SaveProgress_SecondSave_UpdatesClientIpAddress()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Lyon")],
                fixture.AttemptId),
            clientIpAddress: "10.0.0.1");
        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId),
            clientIpAddress: "10.0.0.2");

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.2"));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
    }

    [Test]
    public async Task SaveProgress_MissingIp_KeepsExisting()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId),
            clientIpAddress: "10.0.0.8");
        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.8"));
    }

    [Test]
    public async Task SaveProgress_OversizedClientIp_LeavesExisting()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();
        var oversized = new string('1', QuizAttemptLimits.ClientIpAddressMaxLength + 1);

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId),
            clientIpAddress: "10.0.0.8");
        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId),
            clientIpAddress: oversized);

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.8"));
    }

    [Test]
    public async Task SaveProgress_Unanswered_PersistsZeroScore()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission([], fixture.AttemptId));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].Correct, Is.EqualTo(0));
        Assert.That(listed[0].Total, Is.EqualTo(1));
    }

    [Test]
    public async Task SaveProgress_SecondSave_UpdatesAnswersAndScore()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Lyon")],
                fixture.AttemptId,
                FocusLossCount: 1));

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId,
                FocusLossCount: 2));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].FocusLossCount, Is.EqualTo(2));

        var detail = await fixture.Attempts.GetDetail(fixture.AttemptId);
        Assert.That(detail.AnswersJson, Does.Contain("\"text\":\"Paris\""));
        Assert.That(detail.AnswersJson, Does.Not.Contain("Lyon"));
    }

    [Test]
    public async Task SaveProgress_AfterSubmit_ThrowsConflict()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();
        var submission = new QuizSubmission(
            [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
            fixture.AttemptId);

        await fixture.Taking.Grade(fixture.Code, submission);

        Assert.ThrowsAsync<QuizAttemptConflictException>(() =>
            fixture.Taking.SaveProgress(fixture.Code, submission));
    }

    [Test]
    public async Task SaveProgress_MissingAttempt_ThrowsInvalid()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();
        await fixture.Attempts.DeleteAttempt(fixture.AttemptId);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            fixture.Taking.SaveProgress(
                fixture.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                    fixture.AttemptId,
                    "Ann")));

        Assert.That(ex!.Message, Is.EqualTo("Попытка не найдена."));
        Assert.That(await fixture.Attempts.ListByQuizId(fixture.QuizId), Is.Empty);
    }

    [Test]
    public async Task SaveProgress_WithoutAttemptId_ThrowsInvalid()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            fixture.Taking.SaveProgress(
                fixture.Code,
                new QuizSubmission([new SubmittedAnswer(fixture.QuestionId, null, "Paris")])));

        Assert.That(ex!.Message, Is.EqualTo("Нужна попытка с ФИО."));
        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(listed[0].Correct, Is.Null);
    }

    [Test]
    public async Task SaveProgress_ForeignAttempt_ThrowsInvalid()
    {
        var host = new QuizTestHarness();

        var firstQuestion = Guid.NewGuid();
        var firstId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            firstId,
            "First",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(firstQuestion, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));
        var first = await host.QuizService.GetById(firstId);
        var created = await host.AttemptService.CreateAttempt(first.Code, new CreateAttemptRequest("Ann"));

        var secondQuestion = Guid.NewGuid();
        var secondId = await host.QuizService.Create();
        var secondExisting = await host.QuizService.GetById(secondId);
        await host.QuizService.Save(new QuizContent(
            secondId,
            "Second",
            secondExisting.Code,
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(secondQuestion, "Capital?", QuestionType.OpenText, "Paris", [])
            ]));
        var second = await host.QuizService.GetById(secondId);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            host.Taking.SaveProgress(
                second.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(secondQuestion, null, "Paris")],
                    created.AttemptId)));

        Assert.That(ex!.Message, Is.EqualTo("Попытка относится к другому тесту."));
    }

    [Test]
    public async Task SaveProgress_WhenSubmittedBetweenGetAndPersist_ThrowsConflict()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();
        var progress = new QuizSubmission(
            [new SubmittedAnswer(fixture.QuestionId, null, "Lyon")],
            fixture.AttemptId);
        var submit = new QuizSubmission(
            [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
            fixture.AttemptId);

        fixture.Store.BeforeUpdateProgressIfOpened = () => fixture.Taking.Grade(fixture.Code, submit);

        Assert.ThrowsAsync<QuizAttemptConflictException>(() =>
            fixture.Taking.SaveProgress(fixture.Code, progress));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        var detail = await fixture.Attempts.GetDetail(fixture.AttemptId);
        Assert.That(detail.AnswersJson, Does.Contain("\"text\":\"Paris\""));
        Assert.That(detail.AnswersJson, Does.Not.Contain("Lyon"));
    }

    [Test]
    public async Task SaveProgress_PracticeMode_ThrowsInvalid()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Practice",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await host.QuizService.GetById(quizId);
        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            host.Taking.SaveProgress(
                content.Code,
                new QuizSubmission([new SubmittedAnswer(questionId, null, "Paris")])));

        Assert.That(ex!.Message, Is.EqualTo("Нужна попытка с ФИО."));
        Assert.That(await host.Attempts.ListByQuizId(quizId), Is.Empty);
    }

    [Test]
    public async Task SaveProgress_PracticeModeWithAttemptId_ThrowsInvalid()
    {
        var host = new QuizTestHarness();

        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Practice",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [
                new QuestionContent(questionId, "Capital?", QuestionType.OpenText, "Paris", [])
            ],
            Mode: QuizMode.Practice));

        var content = await host.QuizService.GetById(quizId);
        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            host.Taking.SaveProgress(
                content.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(questionId, null, "Paris")],
                    Guid.NewGuid())));

        Assert.That(ex!.Message, Is.EqualTo("Сбор сведений об ученике для этого теста выключен."));
        Assert.That(await host.Attempts.ListByQuizId(quizId), Is.Empty);
    }

    [Test]
    public async Task Grade_AfterSaveProgress_SubmitsAttempt()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId,
                FocusLossCount: 2));

        var grade = await fixture.Taking.Grade(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId,
                FocusLossCount: 2),
            clientIpAddress: "10.0.0.8");

        Assert.That(grade.Correct, Is.EqualTo(1));
        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].Correct, Is.EqualTo(1));
        Assert.That(listed[0].FocusLossCount, Is.EqualTo(2));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.8"));
        Assert.That(listed[0].SubmittedAt, Is.Not.Null);
    }

    [Test]
    public async Task CreateAttempt_InitializesQuestionProgress()
    {
        var fixture = await QuizTestHarness.CreateControlOpenText();

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].CurrentQuestion, Is.EqualTo(1));
        Assert.That(listed[0].QuestionCount, Is.EqualTo(1));
    }

    [Test]
    public async Task Grade_PersistsCurrentQuestionWithoutEmbeddingInAnswersJson()
    {
        var fixture = await CreateControlTwoQuestions();

        var grade = await fixture.Taking.Grade(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId,
                CurrentQuestion: 2));

        Assert.That(grade.Correct, Is.EqualTo(1));
        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].CurrentQuestion, Is.EqualTo(2));
        Assert.That(listed[0].QuestionCount, Is.EqualTo(2));

        var detail = await fixture.Attempts.GetDetail(fixture.AttemptId);
        Assert.That(detail.AnswersJson, Does.Not.Contain("currentQuestion"));
    }

    [Test]
    public async Task Grade_AfterAttemptDeleted_RecreatesWithCurrentQuestion()
    {
        var fixture = await CreateControlTwoQuestions();
        await fixture.Attempts.DeleteAttempt(fixture.AttemptId);

        var grade = await fixture.Taking.Grade(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId,
                "Ann",
                CurrentQuestion: 2));

        Assert.That(grade.Correct, Is.EqualTo(1));
        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Id, Is.EqualTo(fixture.AttemptId));
        Assert.That(listed[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(listed[0].CurrentQuestion, Is.EqualTo(2));
        Assert.That(listed[0].QuestionCount, Is.EqualTo(2));
    }

    [Test]
    public async Task SaveProgress_PersistsCurrentQuestion()
    {
        var fixture = await CreateControlTwoQuestions();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId,
                CurrentQuestion: 2));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].CurrentQuestion, Is.EqualTo(2));
        Assert.That(listed[0].QuestionCount, Is.EqualTo(2));

        var detail = await fixture.Attempts.GetDetail(fixture.AttemptId);
        Assert.That(detail.AnswersJson, Does.Not.Contain("currentQuestion"));
    }

    [Test]
    public async Task SaveProgress_OmittingCurrentQuestion_PreservesExisting()
    {
        var fixture = await CreateControlTwoQuestions();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId,
                CurrentQuestion: 2));
        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].CurrentQuestion, Is.EqualTo(2));
        Assert.That(listed[0].QuestionCount, Is.EqualTo(2));
    }

    [Test]
    public async Task SaveProgress_ClampsCurrentQuestionAboveCount()
    {
        var fixture = await CreateControlTwoQuestions();

        await fixture.Taking.SaveProgress(
            fixture.Code,
            new QuizSubmission(
                [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                fixture.AttemptId,
                CurrentQuestion: 99));

        var listed = await fixture.Attempts.ListByQuizId(fixture.QuizId);
        Assert.That(listed[0].CurrentQuestion, Is.EqualTo(2));
        Assert.That(listed[0].QuestionCount, Is.EqualTo(2));
    }

    [Test]
    public async Task SaveProgress_RejectsNonPositiveCurrentQuestion()
    {
        var fixture = await CreateControlTwoQuestions();

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(() =>
            fixture.Taking.SaveProgress(
                fixture.Code,
                new QuizSubmission(
                    [new SubmittedAnswer(fixture.QuestionId, null, "Paris")],
                    fixture.AttemptId,
                    CurrentQuestion: 0)));

        Assert.That(ex!.Message, Is.EqualTo("Номер текущего вопроса должен быть положительным."));
    }

    private static async Task<ProgressFixture> CreateControlTwoQuestions()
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
                new QuestionContent(secondId, "River?", QuestionType.OpenText, "Seine", [])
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
            firstId,
            created.AttemptId);
    }
}
