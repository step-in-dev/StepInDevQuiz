using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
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
}
