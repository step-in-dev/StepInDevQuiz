using System.Globalization;
using Microsoft.Data.Sqlite;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

internal static class LegacyMigrationSql
{
    public static async Task InsertQuizAsync(
        SqliteConnection connection,
        Guid quizId,
        string code,
        DateTimeOffset createdAt)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO "Quizzes" (
                "Id", "Code", "Title", "FolderId", "CreatedAt", "UpdatedAt",
                "MarkScaleId", "Mode", "QuestionShuffle", "TimeLimitMinutes")
            VALUES (
                $id, $code, '', NULL, $now, $now,
                NULL, 'Control', 'All', 0);
            """;
        command.Parameters.AddWithValue("$id", quizId.ToString("D").ToUpperInvariant());
        command.Parameters.AddWithValue("$code", code);
        command.Parameters.AddWithValue(
            "$now",
            createdAt.ToString("yyyy-MM-dd HH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
    }
}
