using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfQuizAttemptClientHostNameTests
{
    private const string AnswersJson = """{"answers":[]}""";
    private const string GradeJson = """{"correct":0,"total":1,"questions":[]}""";
    private const string SnapshotJson =
        """{"id":"00000000-0000-0000-0000-000000000001","title":"T","code":"AAAA2B","questions":[]}""";

    [Test]
    public async Task TryUpdateClientHostName_UpdatesNullHostnameAndRejectsDuplicatesAndMismatches()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>().UseSqlite(connection).Options;
        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var attempt = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow, clientIpAddress: "10.0.0.8");
        db.QuizAttempts.Add(attempt.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        Assert.That(await repository.TryUpdateClientHostName(attempt.Id, "10.0.0.8", "  pc-05.school.local  "), Is.True);
        Assert.That(
            db.ChangeTracker.Entries<QuizAttempt>().Any(entry => entry.Entity.Id == attempt.Id),
            Is.False);

        var loaded = await repository.GetById(attempt.Id);
        Assert.That(loaded!.ClientHostName, Is.EqualTo("pc-05.school.local"));

        Assert.That(await repository.TryUpdateClientHostName(attempt.Id, "10.0.0.8", "pc-05.school.local"), Is.False);
        Assert.That(await repository.TryUpdateClientHostName(attempt.Id, "10.0.0.9", "other-pc"), Is.False);
        Assert.That(await repository.TryUpdateClientHostName(Guid.NewGuid(), "10.0.0.8", "pc-05"), Is.False);

        var listed = await repository.ListByQuizId(quiz.Id);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].ClientHostName, Is.EqualTo("pc-05.school.local"));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.8"));
    }

    [Test]
    public async Task TryUpdateProgressIfOpened_PreservesHostNameOnSameIpAndClearsOnChange()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>().UseSqlite(connection).Options;
        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var attempt = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow, clientIpAddress: "10.0.0.8");
        attempt.SetClientHostName("pc-05.school.local");
        db.QuizAttempts.Add(attempt.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        Assert.That(
            await repository.TryUpdateProgressIfOpened(
                attempt.Id,
                Progress(time.UtcNow.AddMinutes(1), "10.0.0.8")),
            Is.True);
        Assert.That((await repository.GetById(attempt.Id))!.ClientHostName, Is.EqualTo("pc-05.school.local"));

        Assert.That(
            await repository.TryUpdateProgressIfOpened(
                attempt.Id,
                Progress(time.UtcNow.AddMinutes(2), "10.0.0.9")),
            Is.True);
        var afterChange = await repository.GetById(attempt.Id);
        Assert.That(afterChange!.ClientIpAddress, Is.EqualTo("10.0.0.9"));
        Assert.That(afterChange.ClientHostName, Is.Null);
    }

    [Test]
    public async Task Migrate_UpgradesExistingAttemptsWithNullClientHostName()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>().UseSqlite(connection).Options;

        string previousMigration;
        await using (var db = new SqliteQuizDbContext(options))
        {
            var migrations = db.Database.GetMigrations().ToList();
            var index = migrations.FindIndex(name => name.Contains("AddAttemptClientHostName", StringComparison.Ordinal));
            Assert.That(index, Is.GreaterThan(0));
            previousMigration = migrations[index - 1];
            await db.Database.MigrateAsync(previousMigration);
        }

        var now = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
        var quizId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();
        await InsertLegacyQuizAsync(connection, quizId, "AAAAAA", now);
        await using (var db = new SqliteQuizDbContext(options))
        {
            var run = QuizRun.Create(quizId, null, now);
            db.QuizRuns.Add(run);
            await db.SaveChangesAsync();
            await InsertLegacyAttemptAsync(connection, attemptId, quizId, run.Id, "Ann", now);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
            var loaded = await new EfQuizAttemptRepository(db).GetById(attemptId);
            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded!.ClientIpAddress, Is.EqualTo("192.168.1.10"));
            Assert.That(loaded.ClientHostName, Is.Null);

            Assert.That(
                await new EfQuizAttemptRepository(db).TryUpdateClientHostName(
                    attemptId,
                    "192.168.1.10",
                    "pc-05.school.local"),
                Is.True);
            Assert.That((await new EfQuizAttemptRepository(db).GetById(attemptId))!.ClientHostName,
                Is.EqualTo("pc-05.school.local"));
        }
    }

    [Test]
    public async Task Migrate_StoresAndReadsClientHostName()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>().UseSqlite(connection).Options;

        await using (var db = new SqliteQuizDbContext(options))
        {
            QuizDatabase.Migrate(db);
        }

        var time = new StubTimeProvider(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));
        Guid attemptId;
        await using (var db = new SqliteQuizDbContext(options))
        {
            var quiz = QuizAggregate.Create(time);
            db.Quizzes.Add(quiz);
            await db.SaveChangesAsync();

            var attempt = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow, clientIpAddress: "192.168.1.10");
            attempt.SetClientHostName("pc-05.school.local");
            db.QuizAttempts.Add(attempt.WithEnsuredRun(db));
            await db.SaveChangesAsync();
            attemptId = attempt.Id;
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var loaded = await new EfQuizAttemptRepository(db).GetById(attemptId);
            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded!.ClientHostName, Is.EqualTo("pc-05.school.local"));
            Assert.That(loaded.ClientIpAddress, Is.EqualTo("192.168.1.10"));
        }
    }

    private static QuizAttemptProgress Progress(DateTimeOffset timestamp, string clientIpAddress) =>
        new(
            Correct: 0,
            Total: 1,
            AnswersJson: AnswersJson,
            GradeJson: GradeJson,
            QuizSnapshotJson: SnapshotJson,
            Timestamp: timestamp,
            ClientIpAddress: clientIpAddress);

    private static async Task InsertLegacyAttemptAsync(
        SqliteConnection connection,
        Guid attemptId,
        Guid quizId,
        Guid runId,
        string fullName,
        DateTimeOffset openedAt)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO "QuizAttempts" (
                "Id", "QuizId", "RunId", "FullName", "Status", "OpenedAt",
                "ClientIpAddress")
            VALUES (
                $id, $quizId, $runId, $fullName, 'Opened', $openedAt,
                $ip);
            """;
        command.Parameters.AddWithValue("$id", attemptId.ToString("D").ToUpperInvariant());
        command.Parameters.AddWithValue("$quizId", quizId.ToString("D").ToUpperInvariant());
        command.Parameters.AddWithValue("$runId", runId.ToString("D").ToUpperInvariant());
        command.Parameters.AddWithValue("$fullName", fullName);
        command.Parameters.AddWithValue(
            "$openedAt",
            openedAt.ToString("yyyy-MM-dd HH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$ip", "192.168.1.10");
        await command.ExecuteNonQueryAsync();
    }

    private static async Task InsertLegacyQuizAsync(
        SqliteConnection connection,
        Guid quizId,
        string code,
        DateTimeOffset createdAt)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO "Quizzes" (
                "Id", "Code", "Title", "FolderId", "CreatedAt", "UpdatedAt",
                "MarkScaleId", "Mode", "QuestionShuffle", "TimeLimitMinutes")
            VALUES (
                $id, $code, '', NULL, $now, $now,
                NULL, 'Control', 'All', 0);
            """;
        command.Parameters.AddWithValue("$id", quizId.ToString("D").ToUpperInvariant());
        command.Parameters.AddWithValue("$code", code);
        command.Parameters.AddWithValue(
            "$now",
            createdAt.ToString("yyyy-MM-dd HH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
    }
}
