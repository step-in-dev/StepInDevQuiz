using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class OpenTextRuleMigrationTests
{
    [Test]
    public async Task Migrate_AddsOpenTextRuleJsonAndRoundTrips()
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

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        Guid id;
        var questionId = Guid.NewGuid();
        var rule = new OpenTextRule(
            OpenTextMode.Numeric,
            NumericTolerance: 0.01m,
            AdditionalAcceptedAnswers: ["42,0"]);

        await using (var db = new SqliteQuizDbContext(options))
        {
            var service = new QuizService(
                new EfQuizRepository(db),
                new FakeQuizImageRepository(),
                new FakeMarkScaleRepository(),
                new FakeNewQuizDefaultsStore(),
                time);
            id = await service.Create();
            await service.Save(new QuizContent(
                id,
                "Число",
                "AAAA2B",
                time.UtcNow,
                time.UtcNow,
                [
                    new QuestionContent(questionId, "Сколько?", QuestionType.OpenText, "42", []),
                    new QuestionContent(
                        Guid.NewGuid(),
                        "С допуском",
                        QuestionType.OpenText,
                        "42",
                        [],
                        OpenTextRule: rule)
                ]));
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var service = new QuizService(
                new EfQuizRepository(db),
                new FakeQuizImageRepository(),
                new FakeMarkScaleRepository(),
                new FakeNewQuizDefaultsStore(),
                time);
            var loaded = await service.GetById(id);
            Assert.That(loaded.Questions[0].OpenTextRule, Is.Null);
            var loadedRule = loaded.Questions[1].OpenTextRule;
            Assert.That(loadedRule, Is.Not.Null);
            Assert.That(loadedRule!.Mode, Is.EqualTo(OpenTextMode.Numeric));
            Assert.That(loadedRule.NumericTolerance, Is.EqualTo(0.01m));
        }
    }
}
