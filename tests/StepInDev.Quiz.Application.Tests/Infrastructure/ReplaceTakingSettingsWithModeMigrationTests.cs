using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class ReplaceTakingSettingsWithModeMigrationTests
{
    [Test]
    public async Task MigratesExistingQuizzesToControlWithResolvedTimeLimit()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
                    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                    "ProductVersion" TEXT NOT NULL
                );
                """;
            await command.ExecuteNonQueryAsync();
        }

        // Schema as of AddAttemptClientIp (pre-Mode).
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                CREATE TABLE "QuizFolders" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_QuizFolders" PRIMARY KEY,
                    "Name" TEXT NOT NULL,
                    "CreatedAt" TEXT NOT NULL,
                    "UpdatedAt" TEXT NOT NULL
                );
                CREATE TABLE "Quizzes" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_Quizzes" PRIMARY KEY,
                    "Code" TEXT NOT NULL,
                    "Title" TEXT NOT NULL,
                    "FolderId" TEXT NULL,
                    "CreatedAt" TEXT NOT NULL,
                    "UpdatedAt" TEXT NOT NULL,
                    "OverrideTakingSettings" INTEGER NOT NULL,
                    "CollectStudentInfo" INTEGER NOT NULL,
                    "TimeLimitMinutes" INTEGER NULL,
                    CONSTRAINT "FK_Quizzes_QuizFolders_FolderId" FOREIGN KEY ("FolderId") REFERENCES "QuizFolders" ("Id") ON DELETE SET NULL
                );
                CREATE TABLE "Questions" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_Questions" PRIMARY KEY,
                    "Prompt" TEXT NOT NULL,
                    "Type" TEXT NOT NULL,
                    "AcceptedAnswer" TEXT NOT NULL,
                    "Points" INTEGER NOT NULL DEFAULT 1,
                    "Order" INTEGER NOT NULL,
                    "QuizId" TEXT NOT NULL,
                    "ImageId" TEXT NULL,
                    CONSTRAINT "FK_Questions_Quizzes_QuizId" FOREIGN KEY ("QuizId") REFERENCES "Quizzes" ("Id") ON DELETE CASCADE
                );
                CREATE TABLE "QuizAttempts" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_QuizAttempts" PRIMARY KEY,
                    "QuizId" TEXT NOT NULL,
                    "FullName" TEXT NOT NULL,
                    "Status" TEXT NOT NULL,
                    "OpenedAt" TEXT NOT NULL,
                    "SubmittedAt" TEXT NULL,
                    "Correct" INTEGER NULL,
                    "Total" INTEGER NULL,
                    "FocusLossCount" INTEGER NULL,
                    "ClientIpAddress" TEXT NULL,
                    "AnswersJson" TEXT NULL,
                    "GradeJson" TEXT NULL,
                    "QuizSnapshotJson" TEXT NULL,
                    CONSTRAINT "FK_QuizAttempts_Quizzes_QuizId" FOREIGN KEY ("QuizId") REFERENCES "Quizzes" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES
                    ('20261018143617_InitialQuizzes', '10.0.0'),
                    ('20261026160537_AddQuestionImages', '10.0.0'),
                    ('20261101201641_AddAttemptClientIp', '10.0.0');
                """;
            await command.ExecuteNonQueryAsync();
        }

        var now = "2026-01-01 12:00:00+00:00";
        await InsertQuiz(connection, "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", "AAAAAA", 1, null, now);
        await InsertQuiz(connection, "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb", "BBBBBB", 1, 25, now);
        await InsertQuiz(connection, "cccccccc-cccc-cccc-cccc-cccccccccccc", "CCCCCC", 0, 7, now);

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
                SELECT "Code", "Mode", "TimeLimitMinutes"
                FROM "Quizzes"
                ORDER BY "Code"
                """;
            await using var reader = await command.ExecuteReaderAsync();
            var rows = new List<(string Code, string Mode, int Minutes)>();
            while (await reader.ReadAsync())
            {
                rows.Add((reader.GetString(0), reader.GetString(1), reader.GetInt32(2)));
            }

            Assert.That(rows, Is.EqualTo(new[]
            {
                ("AAAAAA", nameof(QuizMode.Control), 10),
                ("BBBBBB", nameof(QuizMode.Control), 25),
                ("CCCCCC", nameof(QuizMode.Control), 10),
            }));
        }
    }

    private static async Task InsertQuiz(
        SqliteConnection connection,
        string id,
        string code,
        int overrideTakingSettings,
        int? timeLimitMinutes,
        string now)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO "Quizzes" (
                "Id", "Code", "Title", "FolderId", "CreatedAt", "UpdatedAt",
                "OverrideTakingSettings", "CollectStudentInfo", "TimeLimitMinutes")
            VALUES ($id, $code, $title, NULL, $now, $now, $override, 1, $minutes);
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$code", code);
        command.Parameters.AddWithValue("$title", code);
        command.Parameters.AddWithValue("$now", now);
        command.Parameters.AddWithValue("$override", overrideTakingSettings);
        command.Parameters.AddWithValue("$minutes", (object?)timeLimitMinutes ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }
}
