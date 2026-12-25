using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Domain.Typing;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfJoinCodeRegistryTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task AddEntities_RegistersAndResolvesAllFourEntityTypes()
    {
        await using var connection = await OpenMigratedConnectionAsync();
        var options = OptionsFor(connection);
        var time = new StubTimeProvider(BaseTime);

        await using (var db = new SqliteQuizDbContext(options))
        {
            await new EfQuizRepository(db).Add(QuizAggregate.Create(time, code: "AAAAAA"));
            await new EfCrosswordRepository(db).Add(
                Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "BBBBBB"));
            var typing = new EfTypingTextRepository(db);
            await typing.Add(TypingText.Create("Текст", TypingLanguage.Ru, "Кот сидит дома.", null, time, "CCCCCC"));
            await typing.AddCatalogConfig(TypingCatalogConfig.CreateDefault("DDDDDD", time));
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var joinCodes = new EfJoinCodeRepository(db);
            Assert.That(await joinCodes.ResolveUserCode("AAAAAA"), Is.EqualTo(JoinCodeTarget.Quiz));
            Assert.That(await joinCodes.ResolveUserCode("BBBBBB"), Is.EqualTo(JoinCodeTarget.Crossword));
            Assert.That(await joinCodes.ResolveUserCode("CCCCCC"), Is.EqualTo(JoinCodeTarget.TypingText));
            Assert.That(await joinCodes.ResolveUserCode("DDDDDD"), Is.EqualTo(JoinCodeTarget.TypingCatalog));
            Assert.That(await joinCodes.ResolveUserCode("EEEEEE"), Is.EqualTo(JoinCodeTarget.None));
            Assert.That(await joinCodes.IsCodeTaken("AAAAAA"), Is.True);
            Assert.That(await joinCodes.IsCodeTaken("EEEEEE"), Is.False);
            Assert.That(await db.JoinCodes.CountAsync(), Is.EqualTo(4));
        }
    }

    [Test]
    public async Task CrossTableConflicts_ThrowDomainExceptionsAndKeepTrackerClean()
    {
        await using var connection = await OpenMigratedConnectionAsync();
        var options = OptionsFor(connection);
        var time = new StubTimeProvider(BaseTime);

        await using (var db = new SqliteQuizDbContext(options))
        {
            await new EfQuizRepository(db).Add(QuizAggregate.Create(time, code: "AAAAAA"));
            await new EfCrosswordRepository(db).Add(
                Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "BBBBBB"));
            await new EfTypingTextRepository(db).Add(
                TypingText.Create("Текст", TypingLanguage.Ru, "Кот сидит дома.", null, time, "CCCCCC"));
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var typingRepo = new EfTypingTextRepository(db);
            var typingConflict = Assert.ThrowsAsync<InvalidTypingTextException>(() =>
                typingRepo.Add(TypingText.Create("Дубль", TypingLanguage.Ru, "Кот сидит дома.", null, time, "BBBBBB")));
            Assert.That(typingConflict!.Message, Is.EqualTo("Код «BBBBBB» уже занят."));
            Assert.That(db.JoinCodes.Local, Is.Empty);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var typingRepo = new EfTypingTextRepository(db);
            var catalogConflict = Assert.ThrowsAsync<InvalidTypingTextException>(() =>
                typingRepo.AddCatalogConfig(TypingCatalogConfig.CreateDefault("AAAAAA", time)));
            Assert.That(catalogConflict!.Message, Is.EqualTo("Код «AAAAAA» уже занят."));
            Assert.That(db.JoinCodes.Local, Is.Empty);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var quizRepo = new EfQuizRepository(db);
            var quizConflict = Assert.ThrowsAsync<InvalidQuizException>(() =>
                quizRepo.Add(QuizAggregate.Create(time, code: "CCCCCC")));
            Assert.That(quizConflict!.Message, Is.EqualTo("Код «CCCCCC» уже занят."));
            Assert.That(db.JoinCodes.Local, Is.Empty);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            db.Quizzes.Add(QuizAggregate.Create(time, code: "EEEEEE"));
            db.Crosswords.Add(Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "EEEEEE"));
            var batchConflict = Assert.ThrowsAsync<InvalidCrosswordException>(() => db.SaveChangesAsync());
            Assert.That(batchConflict!.Message, Is.EqualTo("Код «EEEEEE» уже занят."));
            Assert.That(db.JoinCodes.Local, Is.Empty);
        }
    }

    [Test]
    public async Task SetCode_UpdatesRegistryInSameAndNewDbContext_AndReleasesOldCode()
    {
        await using var connection = await OpenMigratedConnectionAsync();
        var options = OptionsFor(connection);
        var time = new StubTimeProvider(BaseTime);

        Guid quizId;
        await using (var db = new SqliteQuizDbContext(options))
        {
            var quiz = QuizAggregate.Create(time, code: "AAAAAA");
            quizId = quiz.Id;
            await new EfQuizRepository(db).Add(quiz);

            quiz.SetCode("BBBBBB", time.UtcNow.AddMinutes(1));
            await db.SaveChangesAsync();

            var joinCodes = new EfJoinCodeRepository(db);
            Assert.That(await joinCodes.IsCodeTaken("AAAAAA"), Is.False);
            Assert.That(await joinCodes.ResolveUserCode("BBBBBB"), Is.EqualTo(JoinCodeTarget.Quiz));
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var quiz = await db.Quizzes.SingleAsync(item => item.Id == quizId);
            quiz.SetCode("CCCCCC", time.UtcNow.AddMinutes(2));
            await db.SaveChangesAsync();

            var joinCodes = new EfJoinCodeRepository(db);
            Assert.That(await joinCodes.IsCodeTaken("BBBBBB"), Is.False);
            Assert.That(await joinCodes.ResolveUserCode("CCCCCC"), Is.EqualTo(JoinCodeTarget.Quiz));

            await new EfCrosswordRepository(db).Add(
                Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "BBBBBB"));
            Assert.That(await joinCodes.ResolveUserCode("BBBBBB"), Is.EqualTo(JoinCodeTarget.Crossword));
        }
    }

    [Test]
    public async Task DeleteAndFolderRemove_DeletesJoinCodeRowsAndFreesCodes()
    {
        await using var connection = await OpenMigratedConnectionAsync();
        var options = OptionsFor(connection);
        var time = new StubTimeProvider(BaseTime);

        Guid quizFolderId;
        Guid crosswordFolderId;
        Guid typingFolderId;
        Guid standaloneQuizId;
        await using (var db = new SqliteQuizDbContext(options))
        {
            var quizRepo = new EfQuizRepository(db);
            var quizFolder = QuizFolder.Create("Q", time);
            quizFolderId = quizFolder.Id;
            await quizRepo.AddFolder(quizFolder);
            await quizRepo.Add(QuizAggregate.Create(time, folderId: quizFolderId, code: "AAAAAA"));
            var standalone = QuizAggregate.Create(time, code: "BBBBBB");
            standaloneQuizId = standalone.Id;
            await quizRepo.Add(standalone);

            var crosswordRepo = new EfCrosswordRepository(db);
            var crosswordFolder = CrosswordFolder.Create("C", time);
            crosswordFolderId = crosswordFolder.Id;
            await crosswordRepo.AddFolder(crosswordFolder);
            await crosswordRepo.Add(
                Crossword.Create("Кот", crosswordFolderId, SampleLayouts.Cat(), time, "CCCCCC"));

            var typingRepo = new EfTypingTextRepository(db);
            var typingFolder = TypingFolder.Create("T", time);
            typingFolderId = typingFolder.Id;
            await typingRepo.AddFolder(typingFolder);
            await typingRepo.Add(
                TypingText.Create("Текст", TypingLanguage.Ru, "Кот сидит дома.", typingFolderId, time, "DDDDDD"));
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var quizRepo = new EfQuizRepository(db);
            await quizRepo.RemoveQuizzesInFolder(quizFolderId);
            var standalone = await quizRepo.GetById(standaloneQuizId);
            await quizRepo.Remove(standalone!);

            var crosswordRepo = new EfCrosswordRepository(db);
            await crosswordRepo.RemoveCrosswordsInFolder(crosswordFolderId);

            var typingRepo = new EfTypingTextRepository(db);
            await typingRepo.RemoveTextsInFolder(typingFolderId);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            Assert.That(await db.JoinCodes.CountAsync(), Is.EqualTo(0));
            var joinCodes = new EfJoinCodeRepository(db);
            Assert.That(await joinCodes.IsCodeTaken("AAAAAA"), Is.False);
            Assert.That(await joinCodes.IsCodeTaken("BBBBBB"), Is.False);
            Assert.That(await joinCodes.IsCodeTaken("CCCCCC"), Is.False);
            Assert.That(await joinCodes.IsCodeTaken("DDDDDD"), Is.False);
        }
    }

    [Test]
    public async Task NormalEntityEdit_WithoutCodeChange_LeavesJoinCodesUntouched()
    {
        await using var connection = await OpenMigratedConnectionAsync();
        var options = OptionsFor(connection);
        var time = new StubTimeProvider(BaseTime);

        Guid textId;
        await using (var db = new SqliteQuizDbContext(options))
        {
            var text = TypingText.Create("Старое", TypingLanguage.Ru, "Кот сидит дома.", null, time, "AAAAAA");
            textId = text.Id;
            await new EfTypingTextRepository(db).Add(text);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var repo = new EfTypingTextRepository(db);
            var text = await repo.GetById(textId);
            text!.Rename("Новое", time.UtcNow.AddMinutes(5));
            await repo.SaveChanges();

            Assert.That(db.JoinCodes.Local, Is.Empty);
            Assert.That(await new EfJoinCodeRepository(db).ResolveUserCode("AAAAAA"), Is.EqualTo(JoinCodeTarget.TypingText));
        }
    }

    [Test]
    public async Task SetCodeConflict_WhenLocallyTracked_RevertsStateAndAllowsRetry()
    {
        await using var connection = await OpenMigratedConnectionAsync();
        var options = OptionsFor(connection);
        var time = new StubTimeProvider(BaseTime);

        await using var db = new SqliteQuizDbContext(options);
        var quiz = QuizAggregate.Create(time, code: "AAAAAA");
        await new EfQuizRepository(db).Add(quiz);
        await new EfCrosswordRepository(db).Add(
            Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "BBBBBB"));

        quiz.SetCode("BBBBBB", time.UtcNow.AddMinutes(1));
        var conflict = Assert.ThrowsAsync<InvalidQuizException>(() => db.SaveChangesAsync());
        Assert.That(conflict!.Message, Is.EqualTo("Код «BBBBBB» уже занят."));

        var localQuizCode = db.JoinCodes.Local.Single(record => record.EntityType == "Quiz");
        Assert.That(localQuizCode.Code, Is.EqualTo("AAAAAA"));
        Assert.That(db.Entry(localQuizCode).State, Is.EqualTo(EntityState.Unchanged));

        db.ChangeTracker.AutoDetectChangesEnabled = false;
        quiz.SetCode("CCCCCC", time.UtcNow.AddMinutes(2));
        await db.SaveChangesAsync();

        var joinCodes = new EfJoinCodeRepository(db);
        Assert.That(await joinCodes.IsCodeTaken("AAAAAA"), Is.False);
        Assert.That(await joinCodes.ResolveUserCode("CCCCCC"), Is.EqualTo(JoinCodeTarget.Quiz));
    }

    [Test]
    public void SynchronousSaveChanges_TracksConflictsUpdatesAndDeletes()
    {
        using var connection = OpenMigratedConnection();
        var options = OptionsFor(connection);
        var time = new StubTimeProvider(BaseTime);

        using (var db = new SqliteQuizDbContext(options))
        {
            var quiz = QuizAggregate.Create(time, code: "AAAAAA");
            db.Quizzes.Add(quiz);
            db.SaveChanges();

            quiz.SetCode("BBBBBB", time.UtcNow.AddMinutes(1));
            db.SaveChanges();

            Assert.That(db.JoinCodes.AsNoTracking().Single().Code, Is.EqualTo("BBBBBB"));
        }

        using (var db = new SqliteQuizDbContext(options))
        {
            db.Crosswords.Add(Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "BBBBBB"));
            var conflict = Assert.Throws<InvalidCrosswordException>(() => db.SaveChanges());
            Assert.That(conflict!.Message, Is.EqualTo("Код «BBBBBB» уже занят."));
            Assert.That(db.JoinCodes.Local, Is.Empty);
        }

        using (var db = new SqliteQuizDbContext(options))
        {
            var quiz = db.Quizzes.Single();
            db.Quizzes.Remove(quiz);
            db.SaveChanges();
            Assert.That(db.JoinCodes.Count(), Is.EqualTo(0));
        }
    }

    [Test]
    public async Task CatalogSingletonPrimaryKeyConflict_FallsThroughToRepositoryConflictMapper()
    {
        await using var connection = await OpenMigratedConnectionAsync();
        var options = OptionsFor(connection);
        var time = new StubTimeProvider(BaseTime);

        await using (var winnerDb = new SqliteQuizDbContext(options))
        {
            await new EfTypingTextRepository(winnerDb)
                .AddCatalogConfig(TypingCatalogConfig.CreateDefault("AAAAAA", time));
        }

        await using var loserDb = new SqliteQuizDbContext(options);
        var loserRepo = new EfTypingTextRepository(loserDb);
        var ex = Assert.ThrowsAsync<InvalidTypingTextException>(() =>
            loserRepo.AddCatalogConfig(TypingCatalogConfig.CreateDefault("BBBBBB", time)));
        Assert.That(ex!.Message, Is.EqualTo("Каталог текстов уже создан."));
        Assert.That(loserDb.JoinCodes.Local, Is.Empty);

        var loadedAfterRace = await loserRepo.GetCatalogConfig();
        Assert.That(loadedAfterRace, Is.Not.Null);
        Assert.That(loadedAfterRace!.Code, Is.EqualTo("AAAAAA"));
    }

    [Test]
    public async Task CancelledSaveChangesAsync_RevertsStagedJoinCodes()
    {
        await using var connection = await OpenMigratedConnectionAsync();
        var options = OptionsFor(connection);
        var time = new StubTimeProvider(BaseTime);

        await using var db = new SqliteQuizDbContext(options);
        db.Quizzes.Add(QuizAggregate.Create(time, code: "AAAAAA"));

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        Assert.CatchAsync<OperationCanceledException>(() => db.SaveChangesAsync(cts.Token));
        Assert.That(db.JoinCodes.Local, Is.Empty);
    }

    [Test]
    public async Task DetachedUpdate_WithChangedCode_SyncsJoinCodesRegistry()
    {
        await using var connection = await OpenMigratedConnectionAsync();
        var options = OptionsFor(connection);
        var time = new StubTimeProvider(BaseTime);

        QuizAggregate detached;
        await using (var db = new SqliteQuizDbContext(options))
        {
            detached = QuizAggregate.Create(time, code: "AAAAAA");
            await new EfQuizRepository(db).Add(detached);
        }

        detached.SetCode("BBBBBB", time.UtcNow.AddMinutes(1));
        await using (var db = new SqliteQuizDbContext(options))
        {
            db.Quizzes.Update(detached);
            await db.SaveChangesAsync();
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var joinCodes = new EfJoinCodeRepository(db);
            Assert.That(await joinCodes.IsCodeTaken("AAAAAA"), Is.False);
            Assert.That(await joinCodes.ResolveUserCode("BBBBBB"), Is.EqualTo(JoinCodeTarget.Quiz));
        }
    }

    private static SqliteConnection OpenMigratedConnection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var db = new SqliteQuizDbContext(OptionsFor(connection));
        db.Database.Migrate();
        return connection;
    }

    private static async Task<SqliteConnection> OpenMigratedConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new SqliteQuizDbContext(OptionsFor(connection));
        await db.Database.MigrateAsync();
        return connection;
    }

    private static DbContextOptions<SqliteQuizDbContext> OptionsFor(SqliteConnection connection) =>
        new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
}
