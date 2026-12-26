using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Typing;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfTypingAttemptRepositoryTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Add_DuplicateId_DetachesAndThrowsConflict()
    {
        await using var ctx = await OpenAsync();
        var text = await SeedControlTextAsync(ctx.Texts, "AAAAAA");
        var run = await ctx.Runs.EnsureActiveRun(text.Id, BaseTime);

        var attempt = TypingAttempt.Open(text.Id, "Иванов Иван", BaseTime, totalChars: 10);
        attempt.AssignRun(run.Id);
        await ctx.Attempts.Add(attempt);
        ctx.Db.ChangeTracker.Clear();

        var duplicate = TypingAttempt.Open(text.Id, "Другой", BaseTime, totalChars: 10, id: attempt.Id);
        duplicate.AssignRun(run.Id);
        var ex = Assert.ThrowsAsync<QuizAttemptConflictException>(() => ctx.Attempts.Add(duplicate));
        Assert.That(ex!.Message, Is.EqualTo("Попытка уже отправлена."));
        Assert.That(ctx.Db.Entry(duplicate).State, Is.EqualTo(EntityState.Detached));
    }

    [Test]
    public async Task ProgressSubmitRenameAndHostName_WorkAgainstSqlite()
    {
        await using var ctx = await OpenAsync();
        var text = await SeedControlTextAsync(ctx.Texts, "BBBBBB");
        var run = await ctx.Runs.EnsureActiveRun(text.Id, BaseTime);

        var attempt = TypingAttempt.Open(text.Id, "Иванов Иван", BaseTime, totalChars: 20, clientIpAddress: "10.0.0.5");
        attempt.AssignRun(run.Id);
        await ctx.Attempts.Add(attempt);

        var hostSet = await ctx.Attempts.TryUpdateClientHostName(attempt.Id, "10.0.0.5", "pc-05.local");
        Assert.That(hostSet, Is.True);

        var loaded = await ctx.Attempts.GetById(attempt.Id);
        Assert.That(loaded, Is.Not.Null);
        Assert.That(ctx.Db.Entry(loaded!).State, Is.EqualTo(EntityState.Detached));

        var sameIpProgress = await ctx.Attempts.TryUpdateProgressIfOpened(
            attempt.Id, 8, 20, BaseTime.AddSeconds(10), "10.0.0.5");
        Assert.That(sameIpProgress, Is.True);
        var nullIpProgress = await ctx.Attempts.TryUpdateProgressIfOpened(
            attempt.Id, 9, 20, BaseTime.AddSeconds(12), clientIpAddress: null);
        Assert.That(nullIpProgress, Is.True);
        var backwardProgress = await ctx.Attempts.TryUpdateProgressIfOpened(
            attempt.Id, 3, 25, BaseTime.AddSeconds(15), "10.0.0.5");
        Assert.That(backwardProgress, Is.False);
        var afterSameIp = await ctx.Attempts.ListByTextId(text.Id);
        Assert.Multiple(() =>
        {
            Assert.That(afterSameIp[0].TypedChars, Is.EqualTo(9));
            Assert.That(afterSameIp[0].TotalChars, Is.EqualTo(20));
            Assert.That(afterSameIp[0].ClientIpAddress, Is.EqualTo("10.0.0.5"));
            Assert.That(afterSameIp[0].ClientHostName, Is.EqualTo("pc-05.local"));
        });

        var renamed = await ctx.Attempts.TryUpdateFullName(attempt.Id, "  Петров Пётр  ");
        Assert.That(renamed, Is.True);

        var changedIpProgress = await ctx.Attempts.TryUpdateProgressIfOpened(
            attempt.Id, 12, 20, BaseTime.AddSeconds(20), "10.0.0.9");
        Assert.That(changedIpProgress, Is.True);
        var afterChangedIp = await ctx.Attempts.ListByTextId(text.Id);
        Assert.Multiple(() =>
        {
            Assert.That(afterChangedIp[0].FullName, Is.EqualTo("Петров Пётр"));
            Assert.That(afterChangedIp[0].ClientIpAddress, Is.EqualTo("10.0.0.9"));
            Assert.That(afterChangedIp[0].ClientHostName, Is.Null);
        });

        var grownTotalProgress = await ctx.Attempts.TryUpdateProgressIfOpened(
            attempt.Id, 22, 25, BaseTime.AddSeconds(25), clientIpAddress: null);
        Assert.That(grownTotalProgress, Is.True);
        var afterGrown = await ctx.Attempts.ListByTextId(text.Id);
        Assert.Multiple(() =>
        {
            Assert.That(afterGrown[0].TypedChars, Is.EqualTo(22));
            Assert.That(afterGrown[0].TotalChars, Is.EqualTo(25));
            Assert.That(afterGrown[0].ClientIpAddress, Is.EqualTo("10.0.0.9"));
        });

        Assert.That(await ctx.Runs.DeleteRun(Guid.NewGuid()), Is.False);

        attempt.Submit(new TypingAttemptSubmissionData(
            15_000, 20, 19, 1, ["о"], BaseTime.AddSeconds(30), "10.0.0.9"));
        Assert.That(await ctx.Attempts.TrySubmitIfOpened(attempt), Is.True);
        Assert.That(await ctx.Attempts.TrySubmitIfOpened(attempt), Is.False);
        Assert.That(
            await ctx.Attempts.TryUpdateProgressIfOpened(attempt.Id, 20, 20, BaseTime.AddSeconds(35), "10.0.0.9"),
            Is.False);

        var submitted = await ctx.Attempts.ListByTextId(text.Id);
        Assert.Multiple(() =>
        {
            Assert.That(submitted[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
            Assert.That(submitted[0].Cpm, Is.EqualTo(76));
            Assert.That(submitted[0].Accuracy, Is.EqualTo(95.0));
        });
    }

    [Test]
    public async Task Runs_StartSwitchMoveDeleteAndPromoteLatest_WorkAtomically()
    {
        await using var ctx = await OpenAsync();
        var text = await SeedControlTextAsync(ctx.Texts, "CCCCCC");
        var run1 = await ctx.Runs.StartNewRun(text.Id, "8А", BaseTime);
        var run2 = await ctx.Runs.StartNewRun(text.Id, "8Б", BaseTime.AddMinutes(5));
        Assert.That(run2.IsActive, Is.True);

        var a1 = TypingAttempt.Open(text.Id, "Ученик 1", BaseTime.AddMinutes(1), totalChars: 10);
        a1.AssignRun(run1.Id);
        await ctx.Attempts.Add(a1);

        var a2 = TypingAttempt.Open(text.Id, "Ученик 2", BaseTime.AddMinutes(6), totalChars: 10);
        a2.AssignRun(run2.Id);
        a2.Submit(new TypingAttemptSubmissionData(10_000, 10, 10, 0, null, BaseTime.AddMinutes(7)));
        await ctx.Attempts.Add(a2);

        var moved = await ctx.Runs.MoveAttemptsToRun([a1.Id], run2.Id);
        Assert.That(moved, Is.EqualTo(1));

        var (run3, movedToNew, latestActivityAt) =
            await ctx.Runs.MoveAttemptsToNewRun([a2.Id], "8В");
        Assert.Multiple(() =>
        {
            Assert.That(movedToNew, Is.EqualTo(1));
            Assert.That(latestActivityAt, Is.EqualTo(BaseTime.AddMinutes(7)));
            Assert.That(run3.IsActive, Is.False);
        });

        Assert.That(await ctx.Runs.SetActiveRun(run1.Id), Is.True);
        var summaries = await ctx.Runs.ListRunSummaries(text.Id);
        Assert.That(summaries.Single(r => r.Id == run1.Id).IsActive, Is.True);
        Assert.That(summaries.Single(r => r.Id == run2.Id).AttemptCount, Is.EqualTo(1));
        Assert.That(summaries.Single(r => r.Id == run3.Id).AttemptCount, Is.EqualTo(1));

        // Deleting active run promotes the latest remaining run (run3 > run2).
        Assert.That(await ctx.Runs.DeleteRun(run1.Id), Is.True);
        var afterDeleteActive = await ctx.Runs.ListRunSummaries(text.Id);
        Assert.That(afterDeleteActive.Single(r => r.IsActive).Id, Is.EqualTo(run3.Id));

        // Deleting run2 removes a1 explicitly while keeping a2 in run3.
        Assert.That(await ctx.Runs.DeleteRun(run2.Id), Is.True);
        var remaining = await ctx.Attempts.ListByTextId(text.Id);
        Assert.That(remaining.Select(a => a.Id), Is.EqualTo([a2.Id]));
    }

    [Test]
    public async Task DeleteOperations_AndTextCascadeDeletes_RemoveAllDependents()
    {
        await using var ctx = await OpenAsync();
        var folder = TypingFolder.Create("Папка", TimeProvider.System);
        await ctx.Texts.AddFolder(folder);

        var t1 = await SeedControlTextAsync(ctx.Texts, "DDDDDD", folderId: null);
        var t2 = await SeedControlTextAsync(ctx.Texts, "EEEEEE", folderId: null);
        var t3 = await SeedControlTextAsync(ctx.Texts, "FFFFFF", folder.Id);

        var r1 = await ctx.Runs.EnsureActiveRun(t1.Id, BaseTime);
        var a1 = TypingAttempt.Open(t1.Id, "У1", BaseTime, totalChars: 10);
        var a2 = TypingAttempt.Open(t1.Id, "У2", BaseTime.AddSeconds(1), totalChars: 10);
        a1.AssignRun(r1.Id);
        a2.AssignRun(r1.Id);
        await ctx.Attempts.Add(a1);
        await ctx.Attempts.Add(a2);

        Assert.That(await ctx.Attempts.DeleteByIds([a1.Id]), Is.EqualTo(1));
        Assert.That(await ctx.Attempts.DeleteByTextId(t1.Id), Is.EqualTo(1));
        Assert.That(await ctx.Runs.ListRunSummaries(t1.Id), Is.Empty);

        var r2 = await ctx.Runs.EnsureActiveRun(t2.Id, BaseTime);
        var a3 = TypingAttempt.Open(t2.Id, "У3", BaseTime, totalChars: 10);
        a3.AssignRun(r2.Id);
        await ctx.Attempts.Add(a3);
        await ctx.Texts.Remove(t2);
        Assert.That(await ctx.Db.TypingAttempts.CountAsync(a => a.TypingTextId == t2.Id), Is.Zero);
        Assert.That(await ctx.Db.TypingRuns.CountAsync(r => r.TypingTextId == t2.Id), Is.Zero);

        var r3 = await ctx.Runs.EnsureActiveRun(t3.Id, BaseTime);
        var a4 = TypingAttempt.Open(t3.Id, "У4", BaseTime, totalChars: 10);
        a4.AssignRun(r3.Id);
        await ctx.Attempts.Add(a4);
        await ctx.Texts.RemoveTextsInFolder(folder.Id);
        Assert.That(await ctx.Db.TypingTexts.CountAsync(t => t.FolderId == folder.Id), Is.Zero);
        Assert.That(await ctx.Db.TypingAttempts.CountAsync(a => a.TypingTextId == t3.Id), Is.Zero);
        Assert.That(await ctx.Db.TypingRuns.CountAsync(r => r.TypingTextId == t3.Id), Is.Zero);
    }

    private static async Task<TypingText> SeedControlTextAsync(
        EfTypingTextRepository texts,
        string code,
        Guid? folderId = null)
    {
        var text = TypingText.Create("Контроль", TypingLanguage.Ru, "текст для печати.", folderId, TimeProvider.System, code);
        text.Update("Контроль", TypingLanguage.Ru, "текст для печати.", BaseTime, TypingMode.Control, allowHints: false);
        await texts.Add(text);
        return text;
    }

    private static async Task<TestContext> OpenAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var db = new SqliteQuizDbContext(options);
        await db.Database.MigrateAsync();
        return new TestContext(
            connection,
            db,
            new EfTypingTextRepository(db),
            new EfTypingAttemptRepository(db),
            new EfTypingRunRepository(db));
    }

    private sealed record TestContext(
        SqliteConnection Connection,
        SqliteQuizDbContext Db,
        EfTypingTextRepository Texts,
        EfTypingAttemptRepository Attempts,
        EfTypingRunRepository Runs) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }
}
