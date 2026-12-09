using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfQuizImageRepositoryTests
{
    [Test]
    public async Task AddIfMissing_IsIdempotent()
    {
        await using var db = await CreateDb();
        var repository = new EfQuizImageRepository(db);
        var image = QuizImage.Create(TestImages.TinyPng, DateTimeOffset.UtcNow);

        await repository.AddIfMissing(image);
        await repository.AddIfMissing(image);

        Assert.That(await repository.Exists(image.Id), Is.True);
        Assert.That(await db.QuizImages.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task PurgeUnreferenced_KeepsReferencedImages()
    {
        await using var db = await CreateDb();
        var images = new EfQuizImageRepository(db);
        var quizzes = new EfQuizRepository(db);
        var time = new StubTimeProvider(DateTimeOffset.UtcNow);

        var kept = QuizImage.Create(TestImages.TinyPng, time.UtcNow);
        var orphan = QuizImage.Create(TestImages.TinyJpeg, time.UtcNow);
        await images.AddIfMissing(kept);
        await images.AddIfMissing(orphan);

        var quiz = QuizAggregate.Create(time);
        quiz.ReplaceContent(
            "T",
            [
                Question.Create(
                    Guid.NewGuid(),
                    "Prompt",
                    QuestionType.OpenText,
                    "a",
                    [],
                    new QuestionOptions(ImageId: kept.Id))
            ],
            time.UtcNow);
        await quizzes.Add(quiz);

        await images.PurgeUnreferenced();

        Assert.That(await images.Exists(kept.Id), Is.True);
        Assert.That(await images.Exists(orphan.Id), Is.False);
    }

    private static async Task<SqliteQuizDbContext> CreateDb()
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
}
