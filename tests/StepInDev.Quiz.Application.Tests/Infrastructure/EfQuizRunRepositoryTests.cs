using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfQuizRunRepositoryTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task EnsureActiveRun_CreatesOnceAndReuses()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);

        var first = await runs.EnsureActiveRun(quiz.Id, T0);
        var second = await runs.EnsureActiveRun(quiz.Id, T0.AddMinutes(1));

        Assert.That(second.Id, Is.EqualTo(first.Id));
        Assert.That(await db.QuizRuns.CountAsync(run => run.QuizId == quiz.Id), Is.EqualTo(1));
    }

    [Test]
    public async Task StartNewRun_DeactivatesPreviousActiveRun()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var first = await runs.EnsureActiveRun(quiz.Id, T0);

        var second = await runs.StartNewRun(quiz.Id, "5 «Б»", T0.AddMinutes(1));

        Assert.That(second.IsActive, Is.True);
        Assert.That((await runs.GetById(first.Id))!.IsActive, Is.False);
        Assert.That(await runs.GetActiveRun(quiz.Id), Is.Not.Null);
        Assert.That((await runs.GetActiveRun(quiz.Id))!.Id, Is.EqualTo(second.Id));
    }

    [Test]
    public async Task SetActiveRun_SwitchesActiveFlagAtomically()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var first = await runs.EnsureActiveRun(quiz.Id, T0);
        var second = await runs.StartNewRun(quiz.Id, "5 «Б»", T0.AddMinutes(1));

        Assert.That(await runs.SetActiveRun(first.Id), Is.True);

        Assert.That((await runs.GetActiveRun(quiz.Id))!.Id, Is.EqualTo(first.Id));
        Assert.That((await runs.GetById(second.Id))!.IsActive, Is.False);
        Assert.That(
            await db.QuizRuns.CountAsync(run => run.QuizId == quiz.Id && run.IsActive),
            Is.EqualTo(1));
    }

    [Test]
    public async Task SetActiveRun_AlreadyActive_IsNoOpReturnsTrue()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var first = await runs.EnsureActiveRun(quiz.Id, T0);

        Assert.That(await runs.SetActiveRun(first.Id), Is.True);

        Assert.That((await runs.GetActiveRun(quiz.Id))!.Id, Is.EqualTo(first.Id));
    }

    [Test]
    public async Task SetActiveRun_MissingRun_ReturnsFalse()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var first = await runs.EnsureActiveRun(quiz.Id, T0);

        Assert.That(await runs.SetActiveRun(Guid.NewGuid()), Is.False);
        Assert.That((await runs.GetActiveRun(quiz.Id))!.Id, Is.EqualTo(first.Id));
    }

    [Test]
    public async Task DeleteRun_RemovesAttemptsAndPromotesLatestRemaining()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var first = await runs.EnsureActiveRun(quiz.Id, T0);
        await SeedAttemptAsync(db, quiz.Id, first.Id, "Ann", T0);
        var second = await runs.StartNewRun(quiz.Id, "5 «Б»", T0.AddMinutes(5));
        await SeedAttemptAsync(db, quiz.Id, second.Id, "Bob", T0.AddMinutes(5));
        var third = await runs.StartNewRun(quiz.Id, "5 «В»", T0.AddMinutes(10));
        await SeedAttemptAsync(db, quiz.Id, third.Id, "Cara", T0.AddMinutes(10));

        Assert.That(await runs.DeleteRun(third.Id), Is.True);

        var remainingNames = await db.QuizAttempts.Select(attempt => attempt.FullName).ToArrayAsync();
        Assert.That(remainingNames, Has.Length.EqualTo(2));
        Assert.That(remainingNames, Does.Contain("Ann").And.Contain("Bob"));
        Assert.That((await runs.GetActiveRun(quiz.Id))!.Id, Is.EqualTo(second.Id));
        Assert.That(await runs.GetById(third.Id), Is.Null);
    }

    [Test]
    public async Task DeleteRun_DetachesTrackedAttempts()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var run = await runs.EnsureActiveRun(quiz.Id, T0);
        var ann = await SeedAttemptAsync(db, quiz.Id, run.Id, "Ann", T0);

        // Track only the attempt (the run itself is not tracked), as happens
        // when a long-lived context loaded the attempt earlier. Detaching the
        // run alone must not be relied on to cascade-detach the attempt.
        db.ChangeTracker.Clear();
        var trackedAttempt = await db.QuizAttempts.SingleAsync(item => item.Id == ann.Id);
        Assert.That(db.ChangeTracker.Entries<QuizRun>(), Is.Empty);

        Assert.That(await runs.DeleteRun(run.Id), Is.True);

        Assert.That(
            db.ChangeTracker.Entries<QuizAttempt>().Any(entry => entry.Entity.Id == trackedAttempt.Id),
            Is.False);
        Assert.That(await db.QuizAttempts.CountAsync(), Is.EqualTo(0));
    }

    [Test]
    public async Task MoveAttemptsToRun_TargetRunOfAnotherQuiz_Throws()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var otherTime = new StubTimeProvider(T0);
        var otherQuiz = QuizAggregate.Create(otherTime);
        db.Quizzes.Add(otherQuiz);
        await db.SaveChangesAsync();
        var runs = new EfQuizRunRepository(db);
        var run = await runs.EnsureActiveRun(quiz.Id, T0);
        var foreignRun = await runs.StartNewRun(otherQuiz.Id, "Чужое", T0);
        var attempt = await SeedAttemptAsync(db, quiz.Id, run.Id, "Ann", T0);

        Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await runs.MoveAttemptsToRun([attempt.Id], foreignRun.Id));
    }

    [Test]
    public async Task SplitAttemptsToNewRun_FromPivotMovesPivotAndNewer()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var source = await runs.EnsureActiveRun(quiz.Id, T0);
        var first = await SeedAttemptAsync(db, quiz.Id, source.Id, "Ann", T0, submitted: true);
        var second = await SeedAttemptAsync(db, quiz.Id, source.Id, "Bob", T0.AddMinutes(5), submitted: true);
        var third = await SeedAttemptAsync(db, quiz.Id, source.Id, "Cara", T0.AddMinutes(10));

        var (newRun, movedCount, submittedCount, latestActivityAt) =
            await runs.SplitAttemptsToNewRun(second.Id, "Поздние");

        Assert.That(movedCount, Is.EqualTo(2));
        Assert.That(submittedCount, Is.EqualTo(1));
        Assert.That(latestActivityAt, Is.EqualTo(T0.AddMinutes(10)));
        Assert.That(newRun.IsActive, Is.True);
        Assert.That(newRun.CreatedAt, Is.EqualTo(T0.AddMinutes(5)));
        Assert.That((await db.QuizAttempts.SingleAsync(a => a.Id == first.Id)).RunId, Is.EqualTo(source.Id));
        Assert.That((await db.QuizAttempts.SingleAsync(a => a.Id == second.Id)).RunId, Is.EqualTo(newRun.Id));
        Assert.That((await db.QuizAttempts.SingleAsync(a => a.Id == third.Id)).RunId, Is.EqualTo(newRun.Id));
        Assert.That((await runs.GetById(source.Id))!.IsActive, Is.False);
    }

    [Test]
    public async Task MoveAttemptsToRun_MovesMultipleAndSkipsAlreadyInTarget()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var source = await runs.EnsureActiveRun(quiz.Id, T0);
        var ann = await SeedAttemptAsync(db, quiz.Id, source.Id, "Ann", T0);
        var bob = await SeedAttemptAsync(db, quiz.Id, source.Id, "Bob", T0.AddMinutes(1));
        var target = await runs.StartNewRun(quiz.Id, "5 «Б»", T0.AddMinutes(2));
        var cara = await SeedAttemptAsync(db, quiz.Id, target.Id, "Cara", T0.AddMinutes(2));

        var moved = await runs.MoveAttemptsToRun([ann.Id, bob.Id, cara.Id, ann.Id], target.Id);

        Assert.That(moved, Is.EqualTo(2));
        Assert.That((await db.QuizAttempts.SingleAsync(a => a.Id == ann.Id)).RunId,
            Is.EqualTo(target.Id));
        Assert.That((await db.QuizAttempts.SingleAsync(a => a.Id == bob.Id)).RunId,
            Is.EqualTo(target.Id));
        Assert.That((await db.QuizAttempts.SingleAsync(a => a.Id == cara.Id)).RunId,
            Is.EqualTo(target.Id));
    }

    [Test]
    public async Task MoveAttemptsToRun_MissingAttempt_ThrowsAndMovesNothing()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var source = await runs.EnsureActiveRun(quiz.Id, T0);
        var ann = await SeedAttemptAsync(db, quiz.Id, source.Id, "Ann", T0);
        var target = await runs.StartNewRun(quiz.Id, "5 «Б»", T0.AddMinutes(1));

        Assert.ThrowsAsync<QuizAttemptInvalidException>(async () =>
            await runs.MoveAttemptsToRun([ann.Id, Guid.NewGuid()], target.Id));

        Assert.That((await db.QuizAttempts.SingleAsync(a => a.Id == ann.Id)).RunId,
            Is.EqualTo(source.Id));
    }

    [Test]
    public async Task MoveAttemptsToRun_CrossQuizAttempt_ThrowsAndMovesNothing()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var otherQuiz = QuizAggregate.Create(new StubTimeProvider(T0));
        db.Quizzes.Add(otherQuiz);
        await db.SaveChangesAsync();
        var runs = new EfQuizRunRepository(db);
        var source = await runs.EnsureActiveRun(quiz.Id, T0);
        var ann = await SeedAttemptAsync(db, quiz.Id, source.Id, "Ann", T0);
        var foreignRun = await runs.EnsureActiveRun(otherQuiz.Id, T0);
        var foreign = await SeedAttemptAsync(db, otherQuiz.Id, foreignRun.Id, "Mallory", T0);
        var target = await runs.StartNewRun(quiz.Id, "5 «Б»", T0.AddMinutes(1));

        Assert.ThrowsAsync<QuizAttemptInvalidException>(async () =>
            await runs.MoveAttemptsToRun([ann.Id, foreign.Id], target.Id));

        Assert.That((await db.QuizAttempts.SingleAsync(a => a.Id == ann.Id)).RunId,
            Is.EqualTo(source.Id));
        Assert.That((await db.QuizAttempts.SingleAsync(a => a.Id == foreign.Id)).RunId,
            Is.EqualTo(foreignRun.Id));
    }

    [Test]
    public async Task MoveAttemptsToNewRun_ActiveExists_CreatesNonActiveRunAtEarliestOpenedAt()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var source = await runs.EnsureActiveRun(quiz.Id, T0);
        var ann = await SeedAttemptAsync(db, quiz.Id, source.Id, "Ann", T0, submitted: true);
        var bob = await SeedAttemptAsync(db, quiz.Id, source.Id, "Bob", T0.AddMinutes(5), submitted: true);
        var cara = await SeedAttemptAsync(db, quiz.Id, source.Id, "Cara", T0.AddMinutes(10));

        var (newRun, movedCount, submittedCount, latestActivityAt) =
            await runs.MoveAttemptsToNewRun([cara.Id, bob.Id], "Поздние");

        Assert.That(movedCount, Is.EqualTo(2));
        Assert.That(submittedCount, Is.EqualTo(1));
        Assert.That(newRun.IsActive, Is.False);
        Assert.That(newRun.CreatedAt, Is.EqualTo(T0.AddMinutes(5)));
        Assert.That(latestActivityAt, Is.EqualTo(T0.AddMinutes(10)));
        Assert.That((await db.QuizAttempts.SingleAsync(a => a.Id == ann.Id)).RunId,
            Is.EqualTo(source.Id));
        Assert.That((await db.QuizAttempts.SingleAsync(a => a.Id == bob.Id)).RunId,
            Is.EqualTo(newRun.Id));
        Assert.That((await runs.GetActiveRun(quiz.Id))!.Id, Is.EqualTo(source.Id));
    }

    [Test]
    public async Task MoveAttemptsToNewRun_NoActiveRun_BecomesActive()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var inactive = QuizRun.Create(quiz.Id, "Старое", T0, isActive: false);
        db.QuizRuns.Add(inactive);
        await db.SaveChangesAsync();
        var ann = await SeedAttemptAsync(db, quiz.Id, inactive.Id, "Ann", T0);

        var (newRun, movedCount, _, _) =
            await runs.MoveAttemptsToNewRun([ann.Id], "Новое");

        Assert.That(movedCount, Is.EqualTo(1));
        Assert.That(newRun.IsActive, Is.True);
        Assert.That((await runs.GetActiveRun(quiz.Id))!.Id, Is.EqualTo(newRun.Id));
    }

    [Test]
    public async Task DeleteByIds_DeletesBatchInOneCallAndReturnsCount()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var run = await runs.EnsureActiveRun(quiz.Id, T0);
        var ann = await SeedAttemptAsync(db, quiz.Id, run.Id, "Ann", T0);
        var bob = await SeedAttemptAsync(db, quiz.Id, run.Id, "Bob", T0.AddMinutes(1));
        await SeedAttemptAsync(db, quiz.Id, run.Id, "Cara", T0.AddMinutes(2));
        var attempts = new EfQuizAttemptRepository(db);

        var deleted = await attempts.DeleteByIds([ann.Id, bob.Id, bob.Id, Guid.NewGuid()]);

        Assert.That(deleted, Is.EqualTo(2));
        var remainingNames = await db.QuizAttempts.Select(a => a.FullName).ToArrayAsync();
        Assert.That(remainingNames.Single(), Is.EqualTo("Cara"));
        Assert.That(await attempts.DeleteByIds([]), Is.EqualTo(0));
    }

    [Test]
    public async Task ListRunSummaries_CountsAttemptsAndSubmitted()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var first = await runs.EnsureActiveRun(quiz.Id, T0);
        await SeedAttemptAsync(db, quiz.Id, first.Id, "Ann", T0, submitted: true);
        await SeedAttemptAsync(db, quiz.Id, first.Id, "Bob", T0.AddMinutes(1));
        var second = await runs.StartNewRun(quiz.Id, "5 «Б»", T0.AddMinutes(2));

        var rows = await runs.ListRunSummaries(quiz.Id);

        var firstRow = rows.Single(row => row.Id == first.Id);
        Assert.That(firstRow.AttemptCount, Is.EqualTo(2));
        Assert.That(firstRow.SubmittedCount, Is.EqualTo(1));
        Assert.That(firstRow.IsActive, Is.False);
        var secondRow = rows.Single(row => row.Id == second.Id);
        Assert.That(secondRow.AttemptCount, Is.EqualTo(0));
        Assert.That(secondRow.LatestActivityAt, Is.Null);
    }

    [Test]
    public async Task DeleteQuiz_CascadesRunsAndAttempts()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var runs = new EfQuizRunRepository(db);
        var run = await runs.EnsureActiveRun(quiz.Id, T0);
        await SeedAttemptAsync(db, quiz.Id, run.Id, "Ann", T0);

        db.Quizzes.Remove(quiz);
        await db.SaveChangesAsync();

        Assert.That(await db.QuizRuns.CountAsync(), Is.EqualTo(0));
        Assert.That(await db.QuizAttempts.CountAsync(), Is.EqualTo(0));
    }

    [Test]
    public async Task AddQuizRunsMigration_BackfillsOneActiveRunPerQuizWithAttempts()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        string previousMigration;
        await using (var db = new SqliteQuizDbContext(options))
        {
            var migrations = db.Database.GetMigrations().ToList();
            var index = migrations.FindIndex(name => name.Contains("AddQuizRuns", StringComparison.Ordinal));
            Assert.That(index, Is.GreaterThan(0));
            previousMigration = migrations[index - 1];
            await db.Database.MigrateAsync(previousMigration);
        }

        var time = new StubTimeProvider(T0);
        Guid quizId;
        Guid untouchedQuizId;
        await using (var db = new SqliteQuizDbContext(options))
        {
            var quiz = QuizAggregate.Create(time);
            var untouched = QuizAggregate.Create(time);
            quizId = quiz.Id;
            untouchedQuizId = untouched.Id;
            db.Quizzes.AddRange(quiz, untouched);
            await db.SaveChangesAsync();
        }

        await InsertLegacyAttemptAsync(connection, Guid.NewGuid(), quizId, "Ann", T0);
        await InsertLegacyAttemptAsync(connection, Guid.NewGuid(), quizId, "Bob", T0.AddMinutes(3));

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT "Id", "CreatedAt", "IsActive", "Name" FROM "QuizRuns"
            WHERE "QuizId" = $quizId;
            """;
        command.Parameters.AddWithValue("$quizId", quizId.ToString("D").ToUpperInvariant());
        await using var reader = await command.ExecuteReaderAsync();
        Assert.That(await reader.ReadAsync(), Is.True);
        Assert.That(Guid.Parse(reader.GetString(0)), Is.Not.EqualTo(Guid.Empty));
        Assert.That(reader.GetString(1), Does.Contain("2026-12-12"));
        Assert.That(reader.GetInt32(2), Is.EqualTo(1));
        Assert.That(reader.GetString(3), Is.Empty);
        Assert.That(await reader.ReadAsync(), Is.False);

        await using var attemptsCommand = connection.CreateCommand();
        attemptsCommand.CommandText =
            """
            SELECT COUNT(DISTINCT "RunId") FROM "QuizAttempts" WHERE "QuizId" = $quizId;
            """;
        attemptsCommand.Parameters.AddWithValue("$quizId", quizId.ToString("D").ToUpperInvariant());
        var distinctRuns = Convert.ToInt32(await attemptsCommand.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        Assert.That(distinctRuns, Is.EqualTo(1));

        await using var joinCommand = connection.CreateCommand();
        joinCommand.CommandText =
            """
            SELECT COUNT(*) FROM "QuizAttempts" a JOIN "QuizRuns" r ON a."RunId" = r."Id"
            WHERE a."QuizId" = $quizId AND r."QuizId" = $quizId;
            """;
        joinCommand.Parameters.AddWithValue("$quizId", quizId.ToString("D").ToUpperInvariant());
        Assert.That(Convert.ToInt32(await joinCommand.ExecuteScalarAsync(), CultureInfo.InvariantCulture), Is.EqualTo(2));

        await using var untouchedCommand = connection.CreateCommand();
        untouchedCommand.CommandText =
            """SELECT COUNT(*) FROM "QuizRuns" WHERE "QuizId" = $quizId;""";
        untouchedCommand.Parameters.AddWithValue("$quizId", untouchedQuizId.ToString("D").ToUpperInvariant());
        Assert.That(Convert.ToInt32(await untouchedCommand.ExecuteScalarAsync(), CultureInfo.InvariantCulture), Is.EqualTo(0));
    }

    [Test]
    public async Task Add_AttemptWithoutRun_ThrowsInvalidWithClearMessage()
    {
        await using var db = await CreateDbAsync();
        var quiz = await SeedQuizAsync(db);
        var attempt = QuizAttempt.Open(quiz.Id, "Ann", T0);

        var ex = Assert.ThrowsAsync<QuizAttemptInvalidException>(
            async () => await new EfQuizAttemptRepository(db).Add(attempt));

        Assert.That(ex!.Message, Is.EqualTo("Попытка не связана с группой."));
    }

    [Test]
    public async Task EnsureActiveRun_ConcurrentWinner_ReturnsWinnerRun()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"quizruns-race-{Guid.NewGuid():N}.db");
        try
        {
            var winnerOptions = new DbContextOptionsBuilder<SqliteQuizDbContext>()
                .UseSqlite($"Data Source={dbPath}")
                .Options;
            Guid quizId;
            await using (var setupDb = new SqliteQuizDbContext(winnerOptions))
            {
                await setupDb.Database.EnsureCreatedAsync();
                var quiz = QuizAggregate.Create(new StubTimeProvider(T0));
                quizId = quiz.Id;
                setupDb.Quizzes.Add(quiz);
                await setupDb.SaveChangesAsync();
            }

            // Simulate the race: a concurrent writer commits the active run while
            // EnsureActiveRun is saving its own insert (unique-index violation).
            var interceptor = new WinnerInjectionInterceptor(winnerOptions, quizId);
            var loserOptions = new DbContextOptionsBuilder<SqliteQuizDbContext>()
                .UseSqlite($"Data Source={dbPath}")
                .AddInterceptors(interceptor)
                .Options;
            await using var loserDb = new SqliteQuizDbContext(loserOptions);
            var run = await new EfQuizRunRepository(loserDb).EnsureActiveRun(quizId, T0);

            Assert.That(run.Id, Is.EqualTo(interceptor.WinnerId));
            Assert.That(run.IsActive, Is.True);
            await using var verifyDb = new SqliteQuizDbContext(winnerOptions);
            Assert.That(
                await verifyDb.QuizRuns.CountAsync(item => item.QuizId == quizId && item.IsActive),
                Is.EqualTo(1));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var file = dbPath + suffix;
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }
    }

    private sealed class WinnerInjectionInterceptor(
        DbContextOptions<SqliteQuizDbContext> winnerOptions,
        Guid quizId) : SaveChangesInterceptor
    {
        private bool _injected;

        public Guid WinnerId { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (!_injected)
            {
                _injected = true;
                await using var winnerDb = new SqliteQuizDbContext(winnerOptions);
                var winner = QuizRun.Create(quizId, null, T0);
                WinnerId = winner.Id;
                winnerDb.QuizRuns.Add(winner);
                await winnerDb.SaveChangesAsync(cancellationToken);
            }

            return result;
        }
    }

    private static async Task<SqliteQuizDbContext> CreateDbAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    private static async Task<QuizAggregate> SeedQuizAsync(SqliteQuizDbContext db)
    {
        var quiz = QuizAggregate.Create(new StubTimeProvider(T0));
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();
        return quiz;
    }

    private static async Task<QuizAttempt> SeedAttemptAsync(
        SqliteQuizDbContext db,
        Guid quizId,
        Guid runId,
        string fullName,
        DateTimeOffset openedAt,
        bool submitted = false)
    {
        var attempt = QuizAttempt.Open(quizId, fullName, openedAt);
        attempt.AssignRun(runId);
        if (submitted)
        {
            attempt.Submit(new QuizAttemptProgress(1, 1, "{}", "{}", "{}", openedAt.AddMinutes(1)));
        }

        db.QuizAttempts.Add(attempt);
        await db.SaveChangesAsync();
        return attempt;
    }

    private static async Task InsertLegacyAttemptAsync(
        SqliteConnection connection,
        Guid attemptId,
        Guid quizId,
        string fullName,
        DateTimeOffset openedAt)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO "QuizAttempts" (
                "Id", "QuizId", "FullName", "Status", "OpenedAt", "ProgressUpdatedAt", "SubmittedAt",
                "Correct", "Total", "QuestionCount", "CurrentQuestion", "AnswersJson", "GradeJson",
                "QuizSnapshotJson", "ClientIpAddress", "FocusLossCount")
            VALUES (
                $id, $quizId, $fullName, 'Submitted', $openedAt, $openedAt, $submittedAt,
                1, 1, 1, 1, '{}', '{}', '{}', NULL, 0);
            """;
        command.Parameters.AddWithValue("$id", attemptId.ToString("D").ToUpperInvariant());
        command.Parameters.AddWithValue("$quizId", quizId.ToString("D").ToUpperInvariant());
        command.Parameters.AddWithValue("$fullName", fullName);
        command.Parameters.AddWithValue("$openedAt", openedAt.ToString("yyyy-MM-dd HH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$submittedAt", openedAt.AddMinutes(1).ToString("yyyy-MM-dd HH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
    }
}
