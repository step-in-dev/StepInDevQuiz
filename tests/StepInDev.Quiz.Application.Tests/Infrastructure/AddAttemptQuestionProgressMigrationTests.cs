using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class AddAttemptQuestionProgressMigrationTests
{
    [Test]
    public async Task Migrate_AddsNullableQuestionProgressAndRoundTrips()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        var time = new StubTimeProvider(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));
        Guid attemptId;
        Guid quizId;

        await using (var db = new SqliteQuizDbContext(options))
        {
            var quiz = QuizAggregate.Create(time);
            db.Quizzes.Add(quiz);
            await db.SaveChangesAsync();
            quizId = quiz.Id;

            var legacy = QuizAttempt.Open(quiz.Id, "Legacy", time.UtcNow);
            var tracked = QuizAttempt.Open(
                quiz.Id,
                "Tracked",
                time.UtcNow.AddMinutes(1),
                currentQuestion: 1,
                questionCount: 12);
            db.QuizAttempts.Add(legacy.WithEnsuredRun(db));
            db.QuizAttempts.Add(tracked.WithEnsuredRun(db));
            await db.SaveChangesAsync();
            attemptId = tracked.Id;
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var repository = new EfQuizAttemptRepository(db);
            var listed = await repository.ListByQuizId(quizId);
            Assert.That(listed, Has.Count.EqualTo(2));

            var legacyRow = listed.Single(row => row.FullName == "Legacy");
            Assert.That(legacyRow.CurrentQuestion, Is.Null);
            Assert.That(legacyRow.QuestionCount, Is.Null);

            var trackedRow = listed.Single(row => row.FullName == "Tracked");
            Assert.That(trackedRow.CurrentQuestion, Is.EqualTo(1));
            Assert.That(trackedRow.QuestionCount, Is.EqualTo(12));

            var updated = await repository.TryUpdateProgressIfOpened(
                attemptId,
                new QuizAttemptProgress(
                    Correct: 0,
                    Total: 12,
                    AnswersJson: """{"answers":[]}""",
                    GradeJson: """{"correct":0,"total":12,"questions":[]}""",
                    QuizSnapshotJson:
                    """{"id":"00000000-0000-0000-0000-000000000001","title":"T","code":"AAAA2B","questions":[]}""",
                    Timestamp: time.UtcNow.AddMinutes(2),
                    FocusLossCount: 0,
                    CurrentQuestion: 7,
                    QuestionCount: 12));
            Assert.That(updated, Is.True);

            var after = await repository.GetById(attemptId);
            Assert.That(after!.CurrentQuestion, Is.EqualTo(7));
            Assert.That(after.QuestionCount, Is.EqualTo(12));
        }
    }
}
