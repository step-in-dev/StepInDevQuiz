using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class AddCrosswordCodeMigrationTests
{
    [Test]
    public async Task BackfillsExistingCrosswordsWithValidUniqueCodes()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync("20261121135952_AddAttemptProgressUpdatedAt");
        }

        var now = "2026-03-01 08:00:00+00:00";
        var layoutJson =
            """{"rows":1,"columns":3,"placements":[{"number":1,"row":0,"column":0,"direction":"Across","answer":"КОТ","clue":"животное"}]}""";
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                INSERT INTO "Quizzes" (
                    "Id", "Code", "Title", "FolderId", "CreatedAt", "UpdatedAt",
                    "MarkScaleId", "Mode", "QuestionShuffle", "TimeLimitMinutes")
                VALUES (
                    '11111111-1111-1111-1111-111111111111', 'AAAAAA', 'Тест', NULL, $now, $now,
                    NULL, 'Practice', 'All', 0);
                INSERT INTO "Crosswords" ("Id", "Title", "FolderId", "LayoutJson", "CreatedAt", "UpdatedAt")
                VALUES
                    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', 'Первый', NULL, $layout, $now, $now),
                    ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', 'Второй', NULL, $layout, $now, $now);
                """;
            command.Parameters.AddWithValue("$layout", layoutJson);
            command.Parameters.AddWithValue("$now", now);
            await command.ExecuteNonQueryAsync();
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """SELECT "Code" FROM "Crosswords" ORDER BY "Title";""";
            await using var reader = await command.ExecuteReaderAsync();
            Assert.That(await reader.ReadAsync(), Is.True);
            var first = reader.GetString(0);
            Assert.That(JoinCode.IsValid(first), Is.True);
            Assert.That(first, Is.Not.EqualTo("AAAAAA"));
            Assert.That(await reader.ReadAsync(), Is.True);
            var second = reader.GetString(0);
            Assert.That(JoinCode.IsValid(second), Is.True);
            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(second, Is.Not.EqualTo("AAAAAA"));
            Assert.That(await reader.ReadAsync(), Is.False);
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT COUNT(*) FROM pragma_index_list('Crosswords') WHERE name = 'IX_Crosswords_Code'
                """;
            var count = Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
            Assert.That(count, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task RollingBackRepairKeepsCrossTableJoinCodeTriggers()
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

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync("20261122190701_AddCrosswordCode");
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT name FROM sqlite_master
                WHERE type = 'trigger'
                  AND name IN (
                    'TR_Crosswords_Insert_CodeNotInQuizzes',
                    'TR_Crosswords_Update_CodeNotInQuizzes',
                    'TR_Quizzes_Insert_CodeNotInCrosswords',
                    'TR_Quizzes_Update_CodeNotInCrosswords')
                ORDER BY name;
                """;
            await using var reader = await command.ExecuteReaderAsync();
            var names = new List<string>();
            while (await reader.ReadAsync())
            {
                names.Add(reader.GetString(0));
            }

            Assert.That(names, Has.Count.EqualTo(4));
            Assert.That(names[0], Is.EqualTo("TR_Crosswords_Insert_CodeNotInQuizzes"));
            Assert.That(names[1], Is.EqualTo("TR_Crosswords_Update_CodeNotInQuizzes"));
            Assert.That(names[2], Is.EqualTo("TR_Quizzes_Insert_CodeNotInCrosswords"));
            Assert.That(names[3], Is.EqualTo("TR_Quizzes_Update_CodeNotInCrosswords"));
        }
    }
}
