using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class AddJoinCodesTableMigrationTests
{
    private const string PreMigrationId = "20261221191431_AddAttemptClientHostName";

    [Test]
    public async Task MigrateFromPrevious_BackfillsJoinCodesRerollsCollisionsAndDropsTriggers()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = OptionsFor(connection);

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync(PreMigrationId);
        }

        var now = "2026-03-01 08:00:00+00:00";
        var layoutJson =
            """{"rows":1,"columns":3,"placements":[{"number":1,"row":0,"column":0,"direction":"Across","answer":"КОТ","clue":"животное"}]}""";
        var quizId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var crosswordId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var collidingTextId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var cleanTextId = Guid.Parse("44444444-4444-4444-4444-444444444444");

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                INSERT INTO "Quizzes" (
                    "Id", "Code", "Title", "FolderId", "CreatedAt", "UpdatedAt",
                    "MarkScaleId", "Mode", "QuestionShuffle", "TimeLimitMinutes")
                VALUES (
                    $quizId, 'AAAAAA', 'Тест', NULL, $now, $now,
                    NULL, 'Practice', 'All', 0);
                INSERT INTO "Crosswords" ("Id", "Code", "Title", "FolderId", "LayoutJson", "CreatedAt", "UpdatedAt")
                VALUES ($crosswordId, 'BBBBBB', 'Кроссворд', NULL, $layout, $now, $now);
                INSERT INTO "TypingTexts" ("Id", "Code", "Title", "Language", "Body", "FolderId", "CreatedAt", "UpdatedAt")
                VALUES
                    ($collidingTextId, 'AAAAAA', 'Конфликтный', 'Ru', 'Кот сидит дома.', NULL, $now, $now),
                    ($cleanTextId, 'CCCCCC', 'Чистый', 'Ru', 'Кот сидит дома.', NULL, $now, $now);
                INSERT INTO "TypingCatalogConfigs" (
                    "Id", "Code", "EnableRu", "EnableEn", "EnableBe", "ShowBuiltIn", "ShowCustom", "UpdatedAt")
                VALUES (1, 'BBBBBB', 1, 1, 1, 1, 0, $now);
                """;
            command.Parameters.AddWithValue("$quizId", quizId.ToString("D").ToUpperInvariant());
            command.Parameters.AddWithValue("$crosswordId", crosswordId.ToString("D").ToUpperInvariant());
            command.Parameters.AddWithValue("$collidingTextId", collidingTextId.ToString("D").ToUpperInvariant());
            command.Parameters.AddWithValue("$cleanTextId", cleanTextId.ToString("D").ToUpperInvariant());
            command.Parameters.AddWithValue("$layout", layoutJson);
            command.Parameters.AddWithValue("$now", now);
            await command.ExecuteNonQueryAsync();
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var joinCodes = new EfJoinCodeRepository(db);
            Assert.That(await db.JoinCodes.CountAsync(), Is.EqualTo(5));
            Assert.That(await joinCodes.ResolveUserCode("AAAAAA"), Is.EqualTo(JoinCodeTarget.Quiz));
            Assert.That(await joinCodes.ResolveUserCode("BBBBBB"), Is.EqualTo(JoinCodeTarget.Crossword));
            Assert.That(await joinCodes.ResolveUserCode("CCCCCC"), Is.EqualTo(JoinCodeTarget.TypingText));

            var rerolledText = await db.TypingTexts.SingleAsync(item => item.Id == collidingTextId);
            Assert.That(rerolledText.Code, Is.Not.EqualTo("AAAAAA"));
            Assert.That(JoinCode.IsUserCode(rerolledText.Code), Is.True);
            Assert.That(await joinCodes.ResolveUserCode(rerolledText.Code), Is.EqualTo(JoinCodeTarget.TypingText));

            var rerolledCatalog = await db.TypingCatalogConfigs.SingleAsync();
            Assert.That(rerolledCatalog.Code, Is.Not.EqualTo("BBBBBB"));
            Assert.That(JoinCode.IsUserCode(rerolledCatalog.Code), Is.True);
            Assert.That(
                await joinCodes.ResolveUserCode(rerolledCatalog.Code),
                Is.EqualTo(JoinCodeTarget.TypingCatalog));

            var quiz = await db.Quizzes.SingleAsync(item => item.Id == quizId);
            quiz.SetCode("DDDDDD", DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
            Assert.That(await joinCodes.IsCodeTaken("AAAAAA"), Is.False);
            Assert.That(await joinCodes.ResolveUserCode("DDDDDD"), Is.EqualTo(JoinCodeTarget.Quiz));

            var cleanText = await db.TypingTexts.SingleAsync(item => item.Id == cleanTextId);
            db.TypingTexts.Remove(cleanText);
            await db.SaveChangesAsync();
            Assert.That(await joinCodes.IsCodeTaken("CCCCCC"), Is.False);
        }

        Assert.That(await CountLegacyTriggersAsync(connection), Is.EqualTo(0));
    }

    [Test]
    public async Task Rollback_DropsJoinCodesAndRestoresLegacyTriggers()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = OptionsFor(connection);

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync(PreMigrationId);
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT COUNT(*) FROM sqlite_master
                WHERE type = 'table' AND name = 'JoinCodes';
                """;
            var tableCount = Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
            Assert.That(tableCount, Is.EqualTo(0));
        }

        Assert.That(await CountLegacyTriggersAsync(connection), Is.EqualTo(4));
    }

    [Test]
    public async Task MigrateEmptyDatabase_CreatesJoinCodesWithUniqueCodeIndex()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = OptionsFor(connection);

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT "unique" FROM pragma_index_list('JoinCodes') WHERE name = 'IX_JoinCodes_Code';
            """;
        var isUnique = Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        Assert.That(isUnique, Is.EqualTo(1));
    }

    private static async Task<int> CountLegacyTriggersAsync(SqliteConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT COUNT(*) FROM sqlite_master
            WHERE type = 'trigger'
              AND name IN (
                'TR_Crosswords_Insert_CodeNotInQuizzes',
                'TR_Crosswords_Update_CodeNotInQuizzes',
                'TR_Quizzes_Insert_CodeNotInCrosswords',
                'TR_Quizzes_Update_CodeNotInCrosswords');
            """;
        return Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    private static DbContextOptions<SqliteQuizDbContext> OptionsFor(SqliteConnection connection) =>
        new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
}
