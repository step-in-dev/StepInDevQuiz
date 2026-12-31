using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Hosting.Tests;

[SetUpFixture]
public sealed class HostingTestsSetUpFixture
{
    [OneTimeTearDown]
    public void OneTimeTearDown() => TestDatabaseTemplate.Cleanup();
}

/// <summary>
/// Runs EF Core SQLite migrations once per test run and hands out copies of the resulting
/// database file so host factories do not repeat DDL migrations ~100+ times.
/// </summary>
internal static class TestDatabaseTemplate
{
    private static readonly Lazy<string> TemplatePath = new(CreateTemplate, LazyThreadSafetyMode.ExecutionAndPublication);

    public static void CopyTo(string destinationDbPath) =>
        File.Copy(TemplatePath.Value, destinationDbPath, overwrite: true);

    public static void Cleanup()
    {
        if (!TemplatePath.IsValueCreated)
        {
            return;
        }

        var path = TemplatePath.Value;
        TryDelete(path);
        TryDelete(path + "-wal");
        TryDelete(path + "-shm");
    }

    private static string CreateTemplate()
    {
        var id = Guid.NewGuid().ToString("N");
        var dbPath = Path.Combine(Path.GetTempPath(), $"quiz-host-template-{id}.db");
        var contentRoot = Path.Combine(Path.GetTempPath(), $"quiz-host-template-{id}");
        Directory.CreateDirectory(contentRoot);

        try
        {
            var connectionString = $"Data Source={dbPath}";
            var app = QuizWebHost.CreateForTests(
                connectionString,
                contentRoot,
                builder =>
                {
                    builder.Logging.SetMinimumLevel(LogLevel.Warning);
                    builder.WebHost.UseTestServer();
                },
                migrateDatabase: true);

            try
            {
                using var scope = app.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<QuizDbContext>();
                db.Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE);");
                db.Database.ExecuteSqlRaw("PRAGMA journal_mode=DELETE;");
            }
            finally
            {
                app.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }

            using var connection = new SqliteConnection(connectionString);
            SqliteConnection.ClearPool(connection);
            return dbPath;
        }
        finally
        {
            TryDeleteDirectory(contentRoot);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException ex)
        {
            Debug.WriteLine(ex);
        }
    }
}
