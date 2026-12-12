using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizRunServiceTests
{
    [Test]
    public async Task CreateAttempt_CreatesImplicitActiveRunAndAssignsIt()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, _) = await CreateReadyQuizAsync(host);

        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));

        var overview = await runs.ListByQuizId(quizId);
        Assert.That(overview.Runs, Has.Count.EqualTo(1));
        var run = overview.Runs[0];
        Assert.That(run.Name, Is.Empty);
        Assert.That(run.IsActive, Is.True);
        Assert.That(run.AttemptCount, Is.EqualTo(1));
        Assert.That(host.Attempts.Items.Single().RunId, Is.EqualTo(run.Id));
    }

    [Test]
    public async Task CreateAttempt_SecondAttemptReusesActiveRun()
    {
        var host = new QuizTestHarness();
        var (_, code, _) = await CreateReadyQuizAsync(host);

        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Bob"));

        var active = await host.Runs.GetActiveRun(host.Attempts.Items[0].QuizId);
        Assert.That(active, Is.Not.Null);
        Assert.That(host.Attempts.Items[0].RunId, Is.EqualTo(active!.Id));
        Assert.That(host.Attempts.Items[1].RunId, Is.EqualTo(active.Id));
    }

    [Test]
    public async Task StartNewRun_DeactivatesPreviousRunAndCapturesNewAttempts()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, _) = await CreateReadyQuizAsync(host);
        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));

        var started = await runs.StartNewRun(quizId, "5 «Б»");

        Assert.That(started.IsActive, Is.True);
        Assert.That(started.Name, Is.EqualTo("5 «Б»"));
        var overview = await runs.ListByQuizId(quizId);
        Assert.That(overview.Runs.Count(run => run.IsActive), Is.EqualTo(1));
        Assert.That(overview.Runs.Single(run => run.Id == started.Id).AttemptCount, Is.EqualTo(0));

        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Bob"));
        var bob = host.Attempts.Items.Single(attempt => attempt.FullName == "Bob");
        Assert.That(bob.RunId, Is.EqualTo(started.Id));
    }

    [Test]
    public void StartNewRun_UnknownQuiz_ThrowsQuizNotFound()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);

        Assert.ThrowsAsync<QuizNotFoundException>(async () => await runs.StartNewRun(Guid.NewGuid(), null));
    }

    [Test]
    public async Task RenameRun_UpdatesNameAndAllowsEmpty()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, _) = await CreateReadyQuizAsync(host);
        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        var runId = host.Attempts.Items.Single().RunId;

        await runs.RenameRun(runId, "  5 «А» ");
        Assert.That((await runs.ListByQuizId(quizId)).Runs[0].Name, Is.EqualTo("5 «А»"));

        await runs.RenameRun(runId, "   ");
        Assert.That((await runs.ListByQuizId(quizId)).Runs[0].Name, Is.Empty);
    }

    [Test]
    public void RenameRun_MissingRun_ThrowsRunNotFound()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await runs.RenameRun(Guid.NewGuid(), "5 «А»"));

        Assert.That(ex!.Message, Is.EqualTo("Группа не найдена."));
    }

    [Test]
    public async Task SetActiveRun_MakesArchivedRunActiveAndReceivesNewAttempts()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, _) = await CreateReadyQuizAsync(host);
        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        var firstRunId = host.Attempts.Items.Single().RunId;
        var second = await runs.StartNewRun(quizId, "5 «Б»");

        await runs.SetActiveRun(firstRunId);

        var overview = await runs.ListByQuizId(quizId);
        Assert.That(overview.Runs.Count(run => run.IsActive), Is.EqualTo(1));
        Assert.That(overview.Runs.Single(run => run.IsActive).Id, Is.EqualTo(firstRunId));
        Assert.That(overview.Runs.Single(run => run.Id == second.Id).IsActive, Is.False);

        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Cara"));
        Assert.That(
            host.Attempts.Items.Single(attempt => attempt.FullName == "Cara").RunId,
            Is.EqualTo(firstRunId));
    }

    [Test]
    public void SetActiveRun_EmptyId_ThrowsRunNotFound()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await runs.SetActiveRun(Guid.Empty));

        Assert.That(ex!.Message, Is.EqualTo("Группа не найдена."));
    }

    [Test]
    public void SetActiveRun_MissingRun_ThrowsRunNotFound()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await runs.SetActiveRun(Guid.NewGuid()));

        Assert.That(ex!.Message, Is.EqualTo("Группа не найдена."));
    }

    [Test]
    public async Task DeleteRun_RemovesAttemptsAndPromotesLatestRemainingRun()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, _) = await CreateReadyQuizAsync(host);
        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        var firstRunId = host.Attempts.Items.Single().RunId;
        host.Time.UtcNow = host.Time.UtcNow.AddMinutes(5);
        var second = await runs.StartNewRun(quizId, "5 «Б»");
        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Bob"));

        await runs.DeleteRun(second.Id);

        Assert.That(host.Attempts.Items.Select(attempt => attempt.FullName).Single(), Is.EqualTo("Ann"));
        var overview = await runs.ListByQuizId(quizId);
        Assert.That(overview.Runs, Has.Count.EqualTo(1));
        Assert.That(overview.Runs[0].Id, Is.EqualTo(firstRunId));
        Assert.That(overview.Runs[0].IsActive, Is.True);

        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Cara"));
        Assert.That(host.Attempts.Items.Single(attempt => attempt.FullName == "Cara").RunId, Is.EqualTo(firstRunId));
    }

    [Test]
    public void DeleteRun_MissingRun_Throws()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await runs.DeleteRun(Guid.NewGuid()));

        Assert.That(ex!.Message, Is.EqualTo("Группа не найдена."));
    }

    [Test]
    public async Task MoveAttempts_MovesAttemptToAnotherRunOfSameQuiz()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, _) = await CreateReadyQuizAsync(host);
        var created = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        var target = await runs.StartNewRun(quizId, "5 «Б»");

        await runs.MoveAttempts([created.AttemptId], target.Id);

        Assert.That(host.Attempts.Items.Single().RunId, Is.EqualTo(target.Id));
        var overview = await runs.ListByQuizId(quizId);
        Assert.That(overview.Runs.Single(run => run.Id == target.Id).AttemptCount, Is.EqualTo(1));
        Assert.That(overview.Runs.Single(run => run.Id != target.Id).AttemptCount, Is.EqualTo(0));
    }

    [Test]
    public async Task MoveAttempts_ToRunOfAnotherQuiz_Throws()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (_, code, _) = await CreateReadyQuizAsync(host);
        var created = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        var otherQuizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            otherQuizId,
            "Чужой",
            "BBBB3C",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [new QuestionContent(Guid.NewGuid(), "?", QuestionType.OpenText, "x", [])]));
        var foreignRun = await runs.StartNewRun(otherQuizId, "Чужое");

        Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await runs.MoveAttempts([created.AttemptId], foreignRun.Id));
    }

    [Test]
    public async Task SplitFromAttempt_ActiveSource_NewRunBecomesActiveWithBoundaryAttempts()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, questionId) = await CreateReadyQuizAsync(host);
        var first = await SubmitAsync(host, code, questionId, "Ann");
        host.Time.UtcNow = host.Time.UtcNow.AddMinutes(5);
        var second = await SubmitAsync(host, code, questionId, "Bob");
        host.Time.UtcNow = host.Time.UtcNow.AddMinutes(5);
        var third = await SubmitAsync(host, code, questionId, "Cara");

        var result = await runs.SplitFromAttempt(second, "Поздние");

        Assert.That(result.MovedCount, Is.EqualTo(2));
        Assert.That(result.NewRun.IsActive, Is.True);
        Assert.That(result.NewRun.Name, Is.EqualTo("Поздние"));
        Assert.That(result.NewRun.AttemptCount, Is.EqualTo(2));
        Assert.That(result.NewRun.SubmittedCount, Is.EqualTo(2));
        var thirdStored = host.Attempts.Items.Single(attempt => attempt.Id == third);
        Assert.That(result.NewRun.LatestActivityAt,
            Is.EqualTo(thirdStored.SubmittedAt ?? thirdStored.OpenedAt));
        Assert.That(RunIdOf(first), Is.Not.EqualTo(result.NewRun.Id));
        Assert.That(RunIdOf(second), Is.EqualTo(result.NewRun.Id));
        Assert.That(RunIdOf(third), Is.EqualTo(result.NewRun.Id));

        var overview = await runs.ListByQuizId(quizId);
        Assert.That(overview.Runs.Count(run => run.IsActive), Is.EqualTo(1));
        Assert.That(overview.Runs.Single(run => run.IsActive).Id, Is.EqualTo(result.NewRun.Id));

        Guid RunIdOf(Guid attemptId) => host.Attempts.Items.Single(attempt => attempt.Id == attemptId).RunId;
    }

    [Test]
    public async Task SplitFromAttempt_ArchivedSource_NewRunStaysInactive()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, questionId) = await CreateReadyQuizAsync(host);
        var first = await SubmitAsync(host, code, questionId, "Ann");
        host.Time.UtcNow = host.Time.UtcNow.AddMinutes(5);
        await SubmitAsync(host, code, questionId, "Bob");
        var current = await runs.StartNewRun(quizId, "Текущее");

        var result = await runs.SplitFromAttempt(first, "Архив");

        Assert.That(result.MovedCount, Is.EqualTo(2));
        Assert.That(result.NewRun.IsActive, Is.False);
        var overview = await runs.ListByQuizId(quizId);
        Assert.That(overview.Runs.Single(run => run.IsActive).Id, Is.EqualTo(current.Id));
    }

    [Test]
    public async Task ListByQuizId_QuizLastAttemptAtSpansAllRuns()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, questionId) = await CreateReadyQuizAsync(host);
        await SubmitAsync(host, code, questionId, "Ann");
        var firstSubmittedAt = host.Attempts.Items.Single().SubmittedAt;
        await runs.StartNewRun(quizId, "5 «Б»");
        host.Time.UtcNow = host.Time.UtcNow.AddDays(-1);
        await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Bob"));

        var overview = await runs.ListByQuizId(quizId);

        Assert.That(overview.QuizLastAttemptAt, Is.EqualTo(firstSubmittedAt));
    }

    [Test]
    public async Task Grade_UnknownAttemptIdWithFullName_RecreatesAttemptInActiveRun()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, questionId) = await CreateReadyQuizAsync(host);
        var started = await runs.StartNewRun(quizId, "5 «Б»");

        await host.Taking.Grade(
            code,
            new QuizSubmission(
                [new SubmittedAnswer(questionId, null, "Париж")],
                Guid.NewGuid(),
                FullName: "Ann"));

        var stored = host.Attempts.Items.Single();
        Assert.That(stored.Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(stored.FullName, Is.EqualTo("Ann"));
        Assert.That(stored.RunId, Is.EqualTo(started.Id));
    }

    [Test]
    public async Task MoveAttempts_MovesMultipleAtomicallyAndDeduplicates()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, _) = await CreateReadyQuizAsync(host);
        var ann = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        var bob = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Bob"));
        var target = await runs.StartNewRun(quizId, "5 «Б»");

        var moved = await runs.MoveAttempts([ann.AttemptId, bob.AttemptId, ann.AttemptId], target.Id);

        Assert.That(moved, Is.EqualTo(2));
        Assert.That(host.Attempts.Items.Select(attempt => attempt.RunId),
            Is.All.EqualTo(target.Id));
        var overview = await runs.ListByQuizId(quizId);
        Assert.That(overview.Runs.Single(run => run.Id == target.Id).AttemptCount, Is.EqualTo(2));
    }

    [Test]
    public async Task MoveAttempts_AlreadyInTarget_ReturnsZero()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, _) = await CreateReadyQuizAsync(host);
        var ann = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        var target = await runs.StartNewRun(quizId, "5 «Б»");
        await runs.MoveAttempts([ann.AttemptId], target.Id);

        var moved = await runs.MoveAttempts([ann.AttemptId], target.Id);

        Assert.That(moved, Is.EqualTo(0));
        Assert.That(host.Attempts.Items.Single().RunId, Is.EqualTo(target.Id));
    }

    [Test]
    public void MoveAttempts_EmptyOrEmptyGuid_Throws()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);

        Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await runs.MoveAttempts([], Guid.NewGuid()));
        Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await runs.MoveAttempts([Guid.Empty], Guid.NewGuid()));
        Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await runs.MoveAttemptsToNewRun([], null));
    }

    [Test]
    public void MoveAttempts_EmptyTargetRun_ThrowsRunNotFound()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await runs.MoveAttempts([Guid.NewGuid()], Guid.Empty));

        Assert.That(ex!.Message, Is.EqualTo("Группа не найдена."));
    }

    [Test]
    public async Task MoveAttempts_MissingAttempt_RollsBackWholeBatch()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, _) = await CreateReadyQuizAsync(host);
        var ann = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        var sourceRunId = host.Attempts.Items.Single().RunId;
        var target = await runs.StartNewRun(quizId, "5 «Б»");

        Assert.ThrowsAsync<QuizAttemptInvalidException>(async () =>
            await runs.MoveAttempts([ann.AttemptId, Guid.NewGuid()], target.Id));

        Assert.That(host.Attempts.Items.Single().RunId, Is.EqualTo(sourceRunId));
    }

    [Test]
    public async Task MoveAttempts_CrossQuizAttempt_ThrowsAndRollsBack()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, _) = await CreateReadyQuizAsync(host);
        var ann = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        var sourceRunId = host.Attempts.Items.Single().RunId;
        var otherQuizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            otherQuizId,
            "Чужой",
            "BBBB3C",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [new QuestionContent(Guid.NewGuid(), "?", QuestionType.OpenText, "x", [])]));
        var foreignRun = await runs.StartNewRun(otherQuizId, "Чужое");
        var foreign = await host.AttemptService.CreateAttempt(
            (await host.QuizService.GetById(otherQuizId)).Code,
            new CreateAttemptRequest("Mallory"));
        var target = await runs.StartNewRun(quizId, "5 «Б»");

        Assert.ThrowsAsync<QuizAttemptInvalidException>(async () =>
            await runs.MoveAttempts([ann.AttemptId, foreign.AttemptId], target.Id));

        Assert.That(host.Attempts.Items.Single(a => a.Id == ann.AttemptId).RunId,
            Is.EqualTo(sourceRunId));
        Assert.That(host.Attempts.Items.Single(a => a.Id == foreign.AttemptId).RunId,
            Is.EqualTo(foreignRun.Id));
    }

    [Test]
    public async Task MoveAttemptsToNewRun_CreatesNonActiveRunWithEarliestOpenedAt()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, questionId) = await CreateReadyQuizAsync(host);
        var first = await SubmitAsync(host, code, questionId, "Ann");
        host.Time.UtcNow = host.Time.UtcNow.AddMinutes(5);
        var second = await SubmitAsync(host, code, questionId, "Bob");
        host.Time.UtcNow = host.Time.UtcNow.AddMinutes(5);
        var third = await SubmitAsync(host, code, questionId, "Cara");
        var sourceRunId = host.Attempts.Items[0].RunId;
        var secondOpenedAt = host.Attempts.Items.Single(a => a.Id == second).OpenedAt;
        var thirdActivity = host.Attempts.Items.Single(a => a.Id == third).SubmittedAt
            ?? host.Attempts.Items.Single(a => a.Id == third).OpenedAt;

        var result = await runs.MoveAttemptsToNewRun([third, second], "Поздние");

        Assert.That(result.MovedCount, Is.EqualTo(2));
        Assert.That(result.NewRun.IsActive, Is.False);
        Assert.That(result.NewRun.Name, Is.EqualTo("Поздние"));
        Assert.That(result.NewRun.CreatedAt, Is.EqualTo(secondOpenedAt));
        Assert.That(result.NewRun.AttemptCount, Is.EqualTo(2));
        Assert.That(result.NewRun.SubmittedCount, Is.EqualTo(2));
        Assert.That(result.NewRun.LatestActivityAt, Is.EqualTo(thirdActivity));
        Assert.That(host.Attempts.Items.Single(a => a.Id == first).RunId,
            Is.EqualTo(sourceRunId));
        Assert.That(host.Attempts.Items.Single(a => a.Id == second).RunId,
            Is.EqualTo(result.NewRun.Id));
        var overview = await runs.ListByQuizId(quizId);
        Assert.That(overview.Runs.Single(run => run.IsActive).Id, Is.EqualTo(sourceRunId));
    }

    [Test]
    public async Task MoveAttemptsToNewRun_MissingAttempt_CreatesNoRun()
    {
        var host = new QuizTestHarness();
        var runs = new QuizRunService(host.Quizzes, host.Runs, host.Time);
        var (quizId, code, _) = await CreateReadyQuizAsync(host);
        var ann = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest("Ann"));
        var sourceRunId = host.Attempts.Items.Single().RunId;

        Assert.ThrowsAsync<QuizAttemptInvalidException>(async () =>
            await runs.MoveAttemptsToNewRun([ann.AttemptId, Guid.NewGuid()], "Поздние"));

        Assert.That(host.Attempts.Items.Single().RunId, Is.EqualTo(sourceRunId));
        Assert.That((await runs.ListByQuizId(quizId)).Runs, Has.Count.EqualTo(1));
    }

    private static async Task<(Guid QuizId, string Code, Guid QuestionId)> CreateReadyQuizAsync(QuizTestHarness host)
    {
        var questionId = Guid.NewGuid();
        var quizId = await host.QuizService.Create();
        await host.QuizService.Save(new QuizContent(
            quizId,
            "Тест",
            "AAAA2B",
            host.Time.UtcNow,
            host.Time.UtcNow,
            [new QuestionContent(questionId, "Столица?", QuestionType.OpenText, "Париж", [])]));
        var content = await host.QuizService.GetById(quizId);
        return (quizId, content.Code, questionId);
    }

    private static async Task<Guid> SubmitAsync(QuizTestHarness host, string code, Guid questionId, string fullName)
    {
        var created = await host.AttemptService.CreateAttempt(code, new CreateAttemptRequest(fullName));
        await host.Taking.Grade(
            code,
            new QuizSubmission([new SubmittedAnswer(questionId, null, "Париж")], created.AttemptId));
        return created.AttemptId;
    }
}
