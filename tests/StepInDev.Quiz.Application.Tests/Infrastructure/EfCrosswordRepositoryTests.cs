using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfCrosswordRepositoryTests
{
    [Test]
    public async Task FoldersAndLibrary_RoundTripOnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        Guid folderId;
        Guid crosswordId;

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var repository = new EfCrosswordRepository(db);
            var folders = new CrosswordFolderService(repository, time);
            var service = new CrosswordService(repository, time);
            folderId = await folders.Create("Алгебра");
            crosswordId = await service.Create("Кот", folderId, SampleLayouts.CatAndCurrent());
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var repository = new EfCrosswordRepository(db);
            var folders = new CrosswordFolderService(repository, time);
            var service = new CrosswordService(repository, time);
            var library = await service.ListLibrary();
            var folderList = await folders.List();
            var details = await service.GetById(crosswordId);

            Assert.That(folderList, Has.Count.EqualTo(1));
            Assert.That(folderList[0].Name, Is.EqualTo("Алгебра"));
            Assert.That(library, Has.Count.EqualTo(1));
            Assert.That(library[0].Id, Is.EqualTo(crosswordId));
            Assert.That(library[0].FolderId, Is.EqualTo(folderId));
            Assert.That(details.Layout.PlacedCount, Is.EqualTo(2));
            Assert.That(details.Layout.GetCell(0, 0), Is.EqualTo('К'));
            Assert.That(details.Layout.GetCell(2, 2), Is.EqualTo('К'));
        }
    }

    [Test]
    public async Task Rename_PersistsTitle()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        Guid crosswordId;

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var repository = new EfCrosswordRepository(db);
            var service = new CrosswordService(repository, time);
            crosswordId = await service.Create("Старое", folderId: null, SampleLayouts.Cat());
            time.UtcNow = time.UtcNow.AddMinutes(5);
            await service.Rename(crosswordId, "Новое");
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var repository = new EfCrosswordRepository(db);
            var details = await new CrosswordService(repository, time).GetById(crosswordId);
            Assert.That(details.Title, Is.EqualTo("Новое"));
        }
    }
}
