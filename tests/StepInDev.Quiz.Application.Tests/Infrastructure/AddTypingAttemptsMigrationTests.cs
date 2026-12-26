using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StepInDev.Quiz.Domain.Typing;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class AddTypingAttemptsMigrationTests
{
    private string _dbPath = null!;

    [SetUp]
    public void SetUp() => _dbPath = Path.Combine(Path.GetTempPath(), $"typing-attempts-{Guid.NewGuid():N}.db");

    [TearDown]
    public void TearDown()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }

    [Test]
    public async Task EmptyDatabase_MigratesWithTypingAttemptsAndRunsTables()
    {
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        await using var db = new SqliteQuizDbContext(options);
        await db.Database.MigrateAsync();

        var tables = new HashSet<string>(StringComparer.Ordinal);
        await using (var cmd = db.Database.GetDbConnection().CreateCommand())
        {
            cmd.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table';";
            await db.Database.OpenConnectionAsync();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(tables, Does.Contain("TypingRuns"));
            Assert.That(tables, Does.Contain("TypingAttempts"));
        });
    }

    [Test]
    public async Task ExistingTypingText_GetsPracticeModeAndNoHintsAfterMigration()
    {
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        await using (var db = new SqliteQuizDbContext(options))
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261225204017_AddJoinCodesTable");

            var id = Guid.NewGuid();
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO TypingTexts (Id, Code, Title, Language, Body, CreatedAt, UpdatedAt) VALUES ({0}, 'LEGACY', 'Старый текст', 0, 'Кот сидит дома.', '2026-12-20T08:00:00+00:00', '2026-12-20T08:00:00+00:00')",
                id);

            await db.Database.MigrateAsync();

            var migrated = await db.TypingTexts.AsNoTracking().SingleAsync(text => text.Id == id);
            Assert.Multiple(() =>
            {
                Assert.That(migrated.Mode, Is.EqualTo(TypingMode.Practice));
                Assert.That(migrated.AllowHints, Is.False);
            });
        }
    }
}
