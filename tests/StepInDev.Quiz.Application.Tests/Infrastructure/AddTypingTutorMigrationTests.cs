using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class AddTypingTutorMigrationTests
{
    private static readonly string[] ExpectedTables = ["TypingCatalogConfigs", "TypingFolders", "TypingTexts"];

    [Test]
    public async Task MigrateEmptyDatabase_CreatesTypingTablesAndRoundTripsCrud()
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

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT name FROM sqlite_master
                WHERE type = 'table' AND name IN ('TypingFolders', 'TypingTexts', 'TypingCatalogConfigs')
                ORDER BY name;
                """;
            await using var reader = await command.ExecuteReaderAsync();
            var tables = new List<string>();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }

            Assert.That(tables, Is.EqualTo(ExpectedTables));
        }

        var time = TimeProvider.System;
        var builtIn = new BuiltInTypingTexts();
        await using (var db = new SqliteQuizDbContext(options))
        {
            var repository = new EfTypingTextRepository(db, builtIn);
            var folder = TypingFolder.Create("Школа", time);
            await repository.AddFolder(folder);
            var text = TypingText.Create(
                "Кот",
                TypingLanguage.Ru,
                "Кот сидит на тёплом окне.",
                folder.Id,
                time,
                "AAAAAA");
            await repository.Add(text);
            await repository.AddCatalogConfig(TypingCatalogConfig.CreateDefault("BBBBBB", time));

            var loaded = await repository.GetByCode("AAAAAA");
            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded!.Title, Is.EqualTo("Кот"));
            Assert.That(loaded.FolderId, Is.EqualTo(folder.Id));
            Assert.That((await repository.GetCatalogConfig())!.Code, Is.EqualTo("BBBBBB"));
            Assert.That(await repository.ListFolders(), Has.Count.EqualTo(1));
        }
    }
}
