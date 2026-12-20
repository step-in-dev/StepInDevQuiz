using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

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

    [Test]
    public async Task Update_PersistsTitleAndLayout_KeepsCode()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        Guid crosswordId;
        string originalCode;

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var service = new CrosswordService(new EfCrosswordRepository(db), time);
            crosswordId = await service.Create("Старое", folderId: null, SampleLayouts.Cat());
            originalCode = (await service.GetById(crosswordId)).Code;
            time.UtcNow = time.UtcNow.AddMinutes(5);
            await service.Update(crosswordId, "Новое", SampleLayouts.CatAndCurrent());
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var details = await new CrosswordService(new EfCrosswordRepository(db), time).GetById(crosswordId);
            Assert.That(details.Title, Is.EqualTo("Новое"));
            Assert.That(details.Code, Is.EqualTo(originalCode));
            Assert.That(details.Layout.PlacedCount, Is.EqualTo(2));
            Assert.That(details.Layout.GetCell(2, 2), Is.EqualTo('К'));
            Assert.That(details.Layout.Down[0].Clue, Is.EqualTo("электричество"));
        }
    }

    [Test]
    public async Task Update_PersistsClueOnlyChange()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        Guid crosswordId;
        string originalCode;

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var service = new CrosswordService(new EfCrosswordRepository(db), time);
            crosswordId = await service.Create("Кот", folderId: null, SampleLayouts.Cat());
            originalCode = (await service.GetById(crosswordId)).Code;
            var patched = SampleLayouts.Cat().WithClues([new CrosswordEntry("КОТ", "домашнее животное")]);
            await service.Update(crosswordId, "Кот", patched);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var details = await new CrosswordService(new EfCrosswordRepository(db), time).GetById(crosswordId);
            Assert.That(details.Code, Is.EqualTo(originalCode));
            Assert.That(details.Layout.Rows, Is.EqualTo(1));
            Assert.That(details.Layout.Columns, Is.EqualTo(3));
            Assert.That(details.Layout.GetCell(0, 0), Is.EqualTo('К'));
            Assert.That(details.Layout.Across[0].Clue, Is.EqualTo("домашнее животное"));
        }
    }

    [Test]
    public async Task Update_PersistsEntryOrderOnlyChange()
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
            var service = new CrosswordService(new EfCrosswordRepository(db), time);
            crosswordId = await service.Create("Кот", folderId: null, SampleLayouts.CatAndCurrent());
            var reordered = SampleLayouts.CatAndCurrent().WithClues(
            [
                new CrosswordEntry("ТОК", "электричество"),
                new CrosswordEntry("КОТ", "животное")
            ]);
            await service.Update(crosswordId, "Кот", reordered);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var details = await new CrosswordService(new EfCrosswordRepository(db), time).GetById(crosswordId);
            Assert.That(details.Layout.EntryOrder, Is.EqualTo(SampleLayouts.TokThenKot));
            Assert.That(details.Layout.Across[0].Answer, Is.EqualTo("КОТ"));
            Assert.That(details.Layout.Down[0].Answer, Is.EqualTo("ТОК"));
        }
    }

    [Test]
    public async Task LayoutJsonWithoutEntryOrder_FallsBackToAcrossThenDown()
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
            var service = new CrosswordService(new EfCrosswordRepository(db), time);
            crosswordId = await service.Create("Кот", folderId: null, SampleLayouts.CatAndCurrent());
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE Crosswords SET LayoutJson = {0} WHERE Id = {1}",
                """{"rows":3,"columns":3,"placements":[{"number":1,"row":0,"column":0,"direction":"across","answer":"КОТ","clue":"животное"},{"number":2,"row":0,"column":2,"direction":"down","answer":"ТОК","clue":"электричество"}]}""",
                crosswordId);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var details = await new CrosswordService(new EfCrosswordRepository(db), time).GetById(crosswordId);
            Assert.That(details.Layout.EntryOrder, Is.EqualTo(SampleLayouts.KotThenTok));
        }
    }

    [Test]
    public async Task DuplicateFolderName_MapsToInvalidCrosswordException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var repository = new EfCrosswordRepository(db);
        await repository.AddFolder(CrosswordFolder.Create("Алгебра", time));

        var ex = Assert.ThrowsAsync<InvalidCrosswordException>(() =>
            repository.AddFolder(CrosswordFolder.Create("Алгебра", time)));
        Assert.That(ex!.Message, Is.EqualTo("Папка «Алгебра» уже существует."));
    }

    [Test]
    public async Task CorruptLayoutJson_GetById_ThrowsInvalidCrosswordException()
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
            var service = new CrosswordService(new EfCrosswordRepository(db), time);
            crosswordId = await service.Create("Кот", folderId: null, SampleLayouts.Cat());
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE Crosswords SET LayoutJson = {0} WHERE Id = {1}",
                "{not json",
                crosswordId);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var service = new CrosswordService(new EfCrosswordRepository(db), time);
            var ex = Assert.ThrowsAsync<InvalidCrosswordException>(() => service.GetById(crosswordId));
            Assert.That(ex!.Message, Is.EqualTo("Не удалось прочитать сетку кроссворда."));
        }
    }

    [Test]
    public async Task DuplicateCode_MapsToInvalidCrosswordException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var repository = new EfCrosswordRepository(db);
        await repository.Add(Crossword.Create("Первый", folderId: null, SampleLayouts.Cat(), time, "AAAAAA"));

        var ex = Assert.ThrowsAsync<InvalidCrosswordException>(() =>
            repository.Add(Crossword.Create("Второй", folderId: null, SampleLayouts.Cat(), time, "AAAAAA")));
        Assert.That(ex!.Message, Is.EqualTo("Код «AAAAAA» уже занят."));
    }

    [Test]
    public async Task CodeTakenByQuiz_MapsToInvalidCrosswordException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();
        await new EfQuizRepository(db).Add(QuizAggregate.Create(time, code: "AAAAAA"));
        var repository = new EfCrosswordRepository(db);

        var ex = Assert.ThrowsAsync<InvalidCrosswordException>(() =>
            repository.Add(Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "AAAAAA")));
        Assert.That(ex!.Message, Is.EqualTo("Код «AAAAAA» уже занят."));
    }

    [Test]
    public async Task CodeTakenByBuiltInTypingText_MapsToInvalidCrosswordException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var repository = new EfCrosswordRepository(db);

        var ex = Assert.ThrowsAsync<InvalidCrosswordException>(() =>
            repository.Add(Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "28TR54")));
        Assert.That(ex!.Message, Is.EqualTo("Код «28TR54» уже занят."));
    }
}
