using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfQuizAttemptRenameTests
{
    [Test]
    public async Task TryUpdateFullName_UpdatesOpenedAndSubmittedAttemptsWithoutTouchingOtherColumns()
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

        var opened = QuizAttempt.Open(quiz.Id, "Иванов", time.UtcNow, currentQuestion: 1, questionCount: 3);
        var submitted = QuizAttempt.Open(quiz.Id, "Петров", time.UtcNow.AddMinutes(1));
        const string answersJson = """{"answers":[]}""";
        const string gradeJson = """{"correct":2,"total":3,"questions":[]}""";
        const string snapshotJson = """{"id":"00000000-0000-0000-0000-000000000001","title":"T","code":"AAAA2B","questions":[]}""";
        submitted.Submit(new QuizAttemptProgress(
            Correct: 2,
            Total: 3,
            AnswersJson: answersJson,
            GradeJson: gradeJson,
            QuizSnapshotJson: snapshotJson,
            Timestamp: time.UtcNow.AddMinutes(5)));

        db.QuizAttempts.AddRange(opened.WithEnsuredRun(db), submitted.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);

        // Both entities are currently tracked in db.QuizAttempts.Local; TryUpdateFullName
        // must detach them so subsequent GetById reads return the updated FullName.
        var openedUpdated = await repository.TryUpdateFullName(opened.Id, "  Иванов Иван  ");
        var submittedUpdated = await repository.TryUpdateFullName(submitted.Id, "  Петров Пётр  ");

        Assert.That(openedUpdated, Is.True);
        Assert.That(submittedUpdated, Is.True);

        var reloadedOpened = await repository.GetById(opened.Id);
        Assert.That(reloadedOpened, Is.Not.Null);
        Assert.That(reloadedOpened!.FullName, Is.EqualTo("Иванов Иван"));
        Assert.That(reloadedOpened.Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(reloadedOpened.CurrentQuestion, Is.EqualTo(1));
        Assert.That(reloadedOpened.QuestionCount, Is.EqualTo(3));

        var reloadedSubmitted = await repository.GetById(submitted.Id);
        Assert.That(reloadedSubmitted, Is.Not.Null);
        Assert.That(reloadedSubmitted!.FullName, Is.EqualTo("Петров Пётр"));
        Assert.That(reloadedSubmitted.Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(reloadedSubmitted.Correct, Is.EqualTo(2));
        Assert.That(reloadedSubmitted.Total, Is.EqualTo(3));
        Assert.That(reloadedSubmitted.AnswersJson, Is.EqualTo(answersJson));
        Assert.That(reloadedSubmitted.GradeJson, Is.EqualTo(gradeJson));
        Assert.That(reloadedSubmitted.QuizSnapshotJson, Is.EqualTo(snapshotJson));
    }

    [Test]
    public async Task TryUpdateFullName_ReturnsFalseWhenAttemptMissing()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var repository = new EfQuizAttemptRepository(db);
        var updated = await repository.TryUpdateFullName(Guid.NewGuid(), "Иванов Иван");

        Assert.That(updated, Is.False);
    }
}
