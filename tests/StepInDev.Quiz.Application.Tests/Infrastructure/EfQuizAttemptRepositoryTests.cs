using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfQuizAttemptRepositoryTests
{
    [Test]
    public async Task ListByQuizId_OrdersNewestFirstOnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var older = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow);
        db.QuizAttempts.Add(older);
        await db.SaveChangesAsync();

        time.UtcNow = time.UtcNow.AddMinutes(5);
        var newer = QuizAttempt.Open(quiz.Id, "Bob", time.UtcNow);
        db.QuizAttempts.Add(newer);
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        var list = await repository.ListByQuizId(quiz.Id);

        Assert.That(list[0].FullName, Is.EqualTo("Bob"));
        Assert.That(list[1].FullName, Is.EqualTo("Ann"));
        Assert.That(list, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task ListByQuizId_ReturnsListRowsWithoutRequiringJsonBlobs()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var attempt = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow);
        attempt.Submit(
            correct: 1,
            total: 1,
            answersJson: """{"answers":[]}""",
            gradeJson: """{"correct":1,"total":1,"questions":[]}""",
            quizSnapshotJson: """{"id":"00000000-0000-0000-0000-000000000001","title":"T","code":"AAAA2B","questions":[]}""",
            submittedAt: time.UtcNow.AddMinutes(1));
        db.QuizAttempts.Add(attempt);
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        var list = await repository.ListByQuizId(quiz.Id);

        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].FullName, Is.EqualTo("Ann"));
        Assert.That(list[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(list[0].Correct, Is.EqualTo(1));

        var loaded = await repository.GetById(attempt.Id);
        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded!.AnswersJson, Does.Contain("answers"));
        Assert.That(loaded.QuizSnapshotJson, Does.Contain("AAAA2B"));
    }

    [Test]
    public async Task DeleteById_RemovesOnlyThatAttempt()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var keep = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow);
        var remove = QuizAttempt.Open(quiz.Id, "Bob", time.UtcNow.AddMinutes(1));
        db.QuizAttempts.AddRange(keep, remove);
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        Assert.That(await repository.DeleteById(remove.Id), Is.True);
        Assert.That(await repository.DeleteById(remove.Id), Is.False);

        var list = await repository.ListByQuizId(quiz.Id);
        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].FullName, Is.EqualTo("Ann"));
    }

    [Test]
    public async Task Add_DuplicateId_ThrowsAttemptConflict()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var setup = new SqliteQuizDbContext(options);
        await setup.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        setup.Quizzes.Add(quiz);
        await setup.SaveChangesAsync();

        var attemptId = Guid.NewGuid();
        var snapshotJson =
            """{"id":"00000000-0000-0000-0000-000000000001","title":"T","code":"AAAA2B","questions":[]}""";

        await using (var winnerDb = new SqliteQuizDbContext(options))
        {
            var winner = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow, attemptId);
            winner.Submit(
                correct: 1,
                total: 1,
                answersJson: """{"answers":[]}""",
                gradeJson: """{"correct":1,"total":1,"questions":[]}""",
                quizSnapshotJson: snapshotJson,
                submittedAt: time.UtcNow.AddMinutes(1));
            await new EfQuizAttemptRepository(winnerDb).Add(winner);
        }

        // Separate context = concurrent request that lost the race after GetById saw null.
        await using var loserDb = new SqliteQuizDbContext(options);
        var duplicate = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow, attemptId);
        duplicate.Submit(
            correct: 1,
            total: 1,
            answersJson: """{"answers":[]}""",
            gradeJson: """{"correct":1,"total":1,"questions":[]}""",
            quizSnapshotJson: snapshotJson,
            submittedAt: time.UtcNow.AddMinutes(1));

        var ex = Assert.ThrowsAsync<QuizAttemptConflictException>(() =>
            new EfQuizAttemptRepository(loserDb).Add(duplicate));
        Assert.That(ex!.InnerException, Is.InstanceOf<DbUpdateException>());
    }

    [Test]
    public async Task DeleteByQuizId_RemovesAllAttemptsForQuiz()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizA = QuizAggregate.Create(time);
        var quizB = QuizAggregate.Create(time);
        db.Quizzes.AddRange(quizA, quizB);
        await db.SaveChangesAsync();

        db.QuizAttempts.AddRange(
            QuizAttempt.Open(quizA.Id, "Ann", time.UtcNow),
            QuizAttempt.Open(quizA.Id, "Bob", time.UtcNow.AddMinutes(1)),
            QuizAttempt.Open(quizB.Id, "Cara", time.UtcNow.AddMinutes(2)));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        Assert.That(await repository.DeleteByQuizId(quizA.Id), Is.EqualTo(2));
        Assert.That(await repository.ListByQuizId(quizA.Id), Is.Empty);
        Assert.That(await repository.ListByQuizId(quizB.Id), Has.Count.EqualTo(1));
    }
}
