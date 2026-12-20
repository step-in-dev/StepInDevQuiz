using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfQuizRepositoryTests
{
    [Test]
    public async Task ListSummaries_OrdersNewestFirstOnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var older = QuizAggregate.Create(time);
        db.Quizzes.Add(older);
        await db.SaveChangesAsync();

        time.UtcNow = time.UtcNow.AddHours(1);
        var newer = QuizAggregate.Create(time);
        db.Quizzes.Add(newer);
        await db.SaveChangesAsync();

        var repository = new EfQuizRepository(db);
        var list = await repository.ListSummaries();

        Assert.That(list.Select(item => item.Id), Is.EqualTo(new[] { newer.Id, older.Id }));
    }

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
        Guid quizId;

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var repository = new EfQuizRepository(db);
            var folders = new QuizFolderService(repository, time);
            var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            folderId = await folders.Create("Algebra");
            quizId = await quizService.Create(folderId);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var repository = new EfQuizRepository(db);
            var folders = new QuizFolderService(repository, time);
            var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            var library = await quizService.ListLibrary();
            var folderList = await folders.List();

            Assert.That(folderList, Has.Count.EqualTo(1));
            Assert.That(folderList[0].Name, Is.EqualTo("Algebra"));
            Assert.That(library, Has.Count.EqualTo(1));
            Assert.That(library[0].Id, Is.EqualTo(quizId));
            Assert.That(library[0].FolderId, Is.EqualTo(folderId));

            await folders.Delete(folderId);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var quizService = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            var library = await quizService.ListLibrary();
            Assert.That(library, Is.Empty);
            Assert.That(await new QuizFolderService(new EfQuizRepository(db), time).List(), Is.Empty);
        }
    }

    [Test]
    public async Task Save_PersistsAndUpdatesQuestionsOnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        Guid id;
        var questionId = Guid.NewGuid();
        var correctId = Guid.NewGuid();
        var otherId = Guid.NewGuid();

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var service = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            id = await service.Create();
        }

        time.UtcNow = time.UtcNow.AddMinutes(5);
        var content = new QuizContent(
            id,
            "Arithmetic",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "What is 2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(correctId, "4", true),
                        new ChoiceContent(otherId, "5", false)
                    ])
            ]);

        await using (var db = new SqliteQuizDbContext(options))
        {
            var service = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            await service.Save(content);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var service = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            var loaded = await service.GetById(id);
            Assert.That(loaded.Title, Is.EqualTo("Arithmetic"));
            Assert.That(loaded.Questions, Has.Count.EqualTo(1));
            Assert.That(loaded.Questions[0].Prompt, Is.EqualTo("What is 2 + 2?"));
            Assert.That(loaded.Questions[0].Choices[0].IsCorrect, Is.True);

            time.UtcNow = time.UtcNow.AddMinutes(5);
            await service.Save(loaded with
            {
                Title = "Algebra",
                Questions =
                [
                    loaded.Questions[0] with { Prompt = "What is 3 + 3?" }
                ]
            });
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var service = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            var loaded = await service.GetById(id);
            Assert.That(loaded.Title, Is.EqualTo("Algebra"));
            Assert.That(loaded.Questions[0].Prompt, Is.EqualTo("What is 3 + 3?"));
            Assert.That(loaded.Questions[0].Id, Is.EqualTo(questionId));
        }
    }

    [Test]
    public async Task Save_PersistsOpenTextAcceptedAnswerOnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        Guid id;
        var questionId = Guid.NewGuid();

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var service = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            id = await service.Create();
        }

        time.UtcNow = time.UtcNow.AddMinutes(5);
        var content = new QuizContent(
            id,
            "Geography",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Capital of France?",
                    QuestionType.OpenText,
                    "Paris",
                    [])
            ]);

        await using (var db = new SqliteQuizDbContext(options))
        {
            var service = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            await service.Save(content);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var service = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            var loaded = await service.GetById(id);
            Assert.That(loaded.Questions, Has.Count.EqualTo(1));
            Assert.That(loaded.Questions[0].Id, Is.EqualTo(questionId));
            Assert.That(loaded.Questions[0].Type, Is.EqualTo(QuestionType.OpenText));
            Assert.That(loaded.Questions[0].AcceptedAnswer, Is.EqualTo("Paris"));
            Assert.That(loaded.Questions[0].Choices, Is.Empty);
        }
    }

    [Test]
    public async Task Save_PersistsMatchingPairsOnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        Guid id;
        var questionId = Guid.NewGuid();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var service = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            id = await service.Create();
        }

        time.UtcNow = time.UtcNow.AddMinutes(5);
        var content = new QuizContent(
            id,
            "Biology",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Match each term to its meaning.",
                    QuestionType.Matching,
                    string.Empty,
                    [
                        new ChoiceContent(firstId, "photosynthesis", false, "plants make food from light"),
                        new ChoiceContent(secondId, "respiration", false, "cells release energy"),
                        new ChoiceContent(thirdId, "transpiration", false, "water leaves the plant")
                    ])
            ]);

        await using (var db = new SqliteQuizDbContext(options))
        {
            var service = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            await service.Save(content);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var service = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
            var loaded = await service.GetById(id);
            Assert.That(loaded.Questions, Has.Count.EqualTo(1));
            Assert.That(loaded.Questions[0].Type, Is.EqualTo(QuestionType.Matching));
            Assert.That(loaded.Questions[0].Choices[0].Text, Is.EqualTo("photosynthesis"));
            Assert.That(loaded.Questions[0].Choices[0].Match, Is.EqualTo("plants make food from light"));
            Assert.That(loaded.Questions[0].Choices[1].Match, Is.EqualTo("cells release energy"));
            Assert.That(loaded.Questions[0].Choices[2].Match, Is.EqualTo("water leaves the plant"));
        }
    }

    [Test]
    public async Task RegenerateCode_DoesNotReinsertExistingQuestions()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var quizService = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var id = await quizService.Create();
        var questionId = Guid.NewGuid();
        var before = await quizService.GetById(id);
        await quizService.Save(new QuizContent(
            id,
            "Ready",
            before.Code,
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    questionId,
                    "Pick one",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "A", true),
                        new ChoiceContent(Guid.NewGuid(), "B", false)
                    ])
            ]));

        var regenerated = await quizService.RegenerateCode(id);
        var loaded = await quizService.GetById(id);

        Assert.That(regenerated, Is.Not.EqualTo(before.Code));
        Assert.That(loaded.Code, Is.EqualTo(regenerated));
        Assert.That(loaded.Questions, Has.Count.EqualTo(1));
        Assert.That(loaded.Questions[0].Id, Is.EqualTo(questionId));
    }

    [Test]
    public async Task Save_AfterLoadingAnotherQuiz_DoesNotReinsertTrackedQuestions()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        // One repository instance — same as a DI scope in CreateVariantAndOpenAsync.
        var service = new QuizService(new EfQuizRepository(db), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var sourceId = await service.Create();
        var source = await service.GetById(sourceId);
        var sourceQuestionId = Guid.NewGuid();
        await service.Save(source with
        {
            Title = "Source",
            Questions =
            [
                new QuestionContent(
                    sourceQuestionId,
                    "Pick one",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "A", true),
                        new ChoiceContent(Guid.NewGuid(), "B", false)
                    ])
            ]
        });

        _ = await service.GetById(sourceId);
        var variantId = await service.Create();
        var blank = await service.GetById(variantId);
        var variantQuestionId = Guid.NewGuid();

        Assert.DoesNotThrowAsync(async () =>
            await service.Save(blank with
            {
                Title = "Source — вариант 2",
                Questions =
                [
                    new QuestionContent(
                        variantQuestionId,
                        "Pick another",
                        QuestionType.SingleChoice,
                        string.Empty,
                        [
                            new ChoiceContent(Guid.NewGuid(), "C", true),
                            new ChoiceContent(Guid.NewGuid(), "D", false)
                        ])
                ]
            }));

        var loadedVariant = await service.GetById(variantId);
        var loadedSource = await service.GetById(sourceId);
        Assert.That(loadedVariant.Questions, Has.Count.EqualTo(1));
        Assert.That(loadedVariant.Questions[0].Id, Is.EqualTo(variantQuestionId));
        Assert.That(loadedSource.Questions, Has.Count.EqualTo(1));
        Assert.That(loadedSource.Questions[0].Id, Is.EqualTo(sourceQuestionId));
        Assert.That(await db.Questions.CountAsync(), Is.EqualTo(2));
    }

    [Test]
    public async Task CodeTakenByCrossword_MapsToInvalidQuizException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();
        await new EfCrosswordRepository(db).Add(
            Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "AAAAAA"));
        var repository = new EfQuizRepository(db);

        var ex = Assert.ThrowsAsync<InvalidQuizException>(() =>
            repository.Add(QuizAggregate.Create(time, code: "AAAAAA")));
        Assert.That(ex!.Message, Is.EqualTo("Код «AAAAAA» уже занят."));
    }

    [Test]
    public async Task CodeTakenByBuiltInTypingText_MapsToInvalidQuizException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var repository = new EfQuizRepository(db);

        var ex = Assert.ThrowsAsync<InvalidQuizException>(() =>
            repository.Add(QuizAggregate.Create(time, code: "28TR54")));
        Assert.That(ex!.Message, Is.EqualTo("Код «28TR54» уже занят."));
    }

    [Test]
    public async Task DuplicateFolderName_MapsToInvalidQuizException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

        await using (var winnerDb = new SqliteQuizDbContext(options))
        {
            await winnerDb.Database.EnsureCreatedAsync();
            await new EfQuizRepository(winnerDb).AddFolder(QuizFolder.Create("Алгебра", time));
        }

        await using var loserDb = new SqliteQuizDbContext(options);
        var ex = Assert.ThrowsAsync<InvalidQuizException>(() =>
            new EfQuizRepository(loserDb).AddFolder(QuizFolder.Create("Алгебра", time)));
        Assert.That(ex!.Message, Is.EqualTo("Папка «Алгебра» уже существует."));
    }

    [Test]
    public async Task DuplicateFolderRename_MapsToInvalidQuizException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

        Guid geometryId;
        await using (var winnerDb = new SqliteQuizDbContext(options))
        {
            await winnerDb.Database.EnsureCreatedAsync();
            var repository = new EfQuizRepository(winnerDb);
            await repository.AddFolder(QuizFolder.Create("Алгебра", time));
            var geometry = QuizFolder.Create("Геометрия", time);
            await repository.AddFolder(geometry);
            geometryId = geometry.Id;
        }

        await using var loserDb = new SqliteQuizDbContext(options);
        var loser = new EfQuizRepository(loserDb);
        var folder = await loser.GetFolderById(geometryId);
        Assert.That(folder, Is.Not.Null);
        folder!.Rename("Алгебра", time.GetUtcNow());
        var ex = Assert.ThrowsAsync<InvalidQuizException>(() => loser.SaveChanges());
        Assert.That(ex!.Message, Is.EqualTo("Папка «Алгебра» уже существует."));
    }
}
