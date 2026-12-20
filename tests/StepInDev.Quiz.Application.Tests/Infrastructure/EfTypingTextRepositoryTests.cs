using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Domain.Typing;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfTypingTextRepositoryTests
{
    [Test]
    public async Task Add_DuplicateFolderName_MapsToInvalidTypingTextException()
    {
        await using var db = await OpenMigratedAsync();
        var repository = new EfTypingTextRepository(db, new BuiltInTypingTexts());
        var time = TimeProvider.System;
        await repository.AddFolder(TypingFolder.Create("Школа", time));

        var ex = Assert.ThrowsAsync<InvalidTypingTextException>(
            () => repository.AddFolder(TypingFolder.Create("Школа", time)));
        Assert.That(ex!.Message, Is.EqualTo("Папка «Школа» уже существует."));
    }

    [Test]
    public async Task Add_DuplicateJoinCode_MapsToInvalidTypingTextException()
    {
        await using var db = await OpenMigratedAsync();
        var repository = new EfTypingTextRepository(db, new BuiltInTypingTexts());
        var time = TimeProvider.System;
        await repository.Add(TypingText.Create("Первый", TypingLanguage.Ru, "текст для печати", null, time, "AAAAAA"));

        var ex = Assert.ThrowsAsync<InvalidTypingTextException>(
            () => repository.Add(TypingText.Create("Второй", TypingLanguage.En, "typing practice", null, time, "AAAAAA")));
        Assert.That(ex!.Message, Is.EqualTo("Код «AAAAAA» уже занят."));
    }

    [Test]
    public async Task Add_CodeTakenByQuiz_MapsToInvalidTypingTextException()
    {
        await using var db = await OpenMigratedAsync();
        var time = TimeProvider.System;
        db.Quizzes.Add(QuizAggregate.Create(time, code: "CCCCCC"));
        await db.SaveChangesAsync();
        var repository = new EfTypingTextRepository(db, new BuiltInTypingTexts());

        var ex = Assert.ThrowsAsync<InvalidTypingTextException>(
            () => repository.Add(TypingText.Create("Текст", TypingLanguage.Ru, "текст для печати", null, time, "CCCCCC")));
        Assert.That(ex!.Message, Is.EqualTo("Код «CCCCCC» уже занят."));
    }

    [Test]
    public async Task Add_BuiltInJoinCode_MapsToInvalidTypingTextException()
    {
        await using var db = await OpenMigratedAsync();
        var repository = new EfTypingTextRepository(db, new BuiltInTypingTexts());

        var ex = Assert.ThrowsAsync<InvalidTypingTextException>(
            () => repository.Add(TypingText.Create("Текст", TypingLanguage.Ru, "текст для печати", null, TimeProvider.System, "28TR54")));
        Assert.That(ex!.Message, Is.EqualTo("Код «28TR54» уже занят."));
    }

    private static async Task<SqliteQuizDbContext> OpenMigratedAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var db = new SqliteQuizDbContext(options);
        await db.Database.MigrateAsync();
        return db;
    }
}
