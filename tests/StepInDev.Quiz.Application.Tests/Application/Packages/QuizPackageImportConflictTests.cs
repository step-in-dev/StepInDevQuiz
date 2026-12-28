using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;

namespace StepInDev.Quiz.Application.Tests.Application.Packages;

[TestFixture]
public sealed class QuizPackageImportConflictTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task AnalyzeImport_ClassifiesNewIdenticalAndChangedIgnoringLocalSettings()
    {
        var time = new StubTimeProvider(BaseTime);
        var repo = new FakeQuizRepository();
        var images = new FakeQuizImageRepository();
        var service = CreatePackageService(repo, images, time);

        var folder = QuizFolder.Create("7 класс", time);
        await repo.AddFolder(folder);
        var storedImage = QuizImage.Create(TestImages.TinyPng, BaseTime);
        await images.AddIfMissing(storedImage);

        var identicalQuiz = CreateQuiz(
            time,
            folder.Id,
            "Циклы",
            QuizMode.Practice,
            timeLimit: 25,
            shuffle: QuestionShuffle.None,
            [OpenQuestion("2+2?", "4", points: 2, imageId: storedImage.Id, rule: new OpenTextRule(OpenTextMode.Numeric, NumericTolerance: 0.1m))]);
        await repo.Add(identicalQuiz);

        var changedQuiz = CreateQuiz(
            time,
            folder.Id,
            "Условия",
            QuizMode.Control,
            timeLimit: 10,
            shuffle: QuestionShuffle.All,
            [OpenQuestion("Старый вопрос?", "да")]);
        await repo.Add(changedQuiz);
        repo.MarkHasAttempts(changedQuiz.Id, BaseTime.AddMinutes(-5));

        var bytes = await service.Export([identicalQuiz.Id, changedQuiz.Id], ["7 класс"]);
        var exported = service.Read(new MemoryStream(bytes));

        var modifiedEntry = exported.Quizzes[1] with
        {
            Questions =
            [
                new QuizPackageQuestion("Новый вопрос?", QuestionType.OpenText, "нет", [])
            ]
        };
        var newEntry = new QuizPackageEntry(
            "7 класс",
            "Новый тест",
            [new QuizPackageQuestion("Кто?", QuestionType.OpenText, "я", [])]);
        var wrongFolderEntry = exported.Quizzes[0] with { FolderName = "8 класс" };

        var doc = exported with
        {
            Folders = ["7 класс", "8 класс"],
            Quizzes = [exported.Quizzes[0], modifiedEntry, newEntry, wrongFolderEntry]
        };

        var analysis = await service.AnalyzeImport(doc);

        Assert.That(analysis.ExistingFolderNames, Does.Contain("7 класс"));
        Assert.That(analysis.Entries, Has.Count.EqualTo(4));
        Assert.Multiple(() =>
        {
            Assert.That(analysis.Entries[0].Status, Is.EqualTo(PackageImportMatchStatus.Identical));
            Assert.That(analysis.Entries[0].OverwriteTargetId, Is.Null);

            Assert.That(analysis.Entries[1].Status, Is.EqualTo(PackageImportMatchStatus.Changed));
            Assert.That(analysis.Entries[1].OverwriteTargetId, Is.EqualTo(changedQuiz.Id));
            Assert.That(analysis.Entries[1].TargetHasAttempts, Is.True);

            Assert.That(analysis.Entries[2].Status, Is.EqualTo(PackageImportMatchStatus.New));
            Assert.That(analysis.Entries[3].Status, Is.EqualTo(PackageImportMatchStatus.New));
        });
    }

    [Test]
    public async Task AnalyzeImport_DetectsTitleCasingPointsAndImageChanges()
    {
        var time = new StubTimeProvider(BaseTime);
        var repo = new FakeQuizRepository();
        var images = new FakeQuizImageRepository();
        var service = CreatePackageService(repo, images, time);

        var image = QuizImage.Create(TestImages.TinyPng, BaseTime);
        await images.AddIfMissing(image);

        var quiz = CreateQuiz(
            time,
            folderId: null,
            "Алгебра",
            QuizMode.Control,
            timeLimit: 10,
            shuffle: QuestionShuffle.All,
            [OpenQuestion("Сколько?", "42", points: 1, imageId: image.Id)]);
        await repo.Add(quiz);

        var bytes = await service.Export([quiz.Id], []);
        var exported = service.Read(new MemoryStream(bytes));

        var casingChange = exported.Quizzes[0] with { Title = "алгебра" };
        var pointsChange = exported.Quizzes[0] with
        {
            Questions = [exported.Quizzes[0].Questions[0] with { Points = 3 }]
        };
        var imageChange = exported.Quizzes[0] with
        {
            Questions = [exported.Quizzes[0].Questions[0] with { Image = "images/other.jpg" }]
        };
        var doc = exported with
        {
            Quizzes = [casingChange, pointsChange, imageChange],
            Images = new Dictionary<string, byte[]>(exported.Images, StringComparer.Ordinal)
            {
                ["images/other.jpg"] = TestImages.TinyJpeg
            }
        };

        var analysis = await service.AnalyzeImport(doc);

        Assert.That(analysis.Entries.Select(e => e.Status), Is.All.EqualTo(PackageImportMatchStatus.Changed));
        Assert.That(analysis.Entries.Select(e => e.OverwriteTargetId), Is.All.EqualTo(quiz.Id));
    }

    [Test]
    public async Task AnalyzeImport_MultipleTitleMatches_DisablesOverwriteWhenNoneIdentical()
    {
        var time = new StubTimeProvider(BaseTime);
        var repo = new FakeQuizRepository();
        var images = new FakeQuizImageRepository();
        var service = CreatePackageService(repo, images, time);

        var first = CreateQuiz(
            time,
            null,
            "Тест",
            QuizMode.Control,
            10,
            QuestionShuffle.All,
            [OpenQuestion("Вопрос 1", "1")]);
        var second = CreateQuiz(
            time,
            null,
            "Тест",
            QuizMode.Control,
            10,
            QuestionShuffle.All,
            [OpenQuestion("Вопрос 2", "2")]);
        await repo.Add(first);
        await repo.Add(second);
        repo.MarkHasAttempts(first.Id, BaseTime);

        var changedDoc = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            BaseTime,
            [],
            [
                new QuizPackageEntry(null, "Тест", [new QuizPackageQuestion("Вопрос 3", QuestionType.OpenText, "3", [])]),
                new QuizPackageEntry(null, "Тест", [new QuizPackageQuestion("Вопрос 2", QuestionType.OpenText, "2", [])])
            ]);

        var analysis = await service.AnalyzeImport(changedDoc);

        Assert.Multiple(() =>
        {
            Assert.That(analysis.Entries[0].Status, Is.EqualTo(PackageImportMatchStatus.Changed));
            Assert.That(analysis.Entries[0].OverwriteTargetId, Is.Null);
            Assert.That(analysis.Entries[0].TargetHasAttempts, Is.False);

            Assert.That(analysis.Entries[1].Status, Is.EqualTo(PackageImportMatchStatus.Identical));
        });
    }

    [Test]
    public async Task Import_AddCopyAndOverwrite_PreserveSettingsAndValidateTargets()
    {
        var time = new StubTimeProvider(BaseTime);
        var repo = new FakeQuizRepository();
        var images = new FakeQuizImageRepository();
        var service = CreatePackageService(repo, images, time);

        var scaleId = Guid.NewGuid();
        var original = QuizAggregate.Create(
            time,
            folderId: null,
            mode: QuizMode.Practice,
            timeLimitMinutes: 30,
            markScaleId: scaleId,
            questionShuffle: QuestionShuffle.None,
            code: "AB23CD");
        original.ReplaceContent("Цикл for", [OpenQuestion("Старый", "1")], BaseTime);
        await repo.Add(original);

        var doc = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            BaseTime,
            [],
            [
                new QuizPackageEntry(null, "Цикл for", [new QuizPackageQuestion("Обновлённый", QuestionType.OpenText, "2", [])]),
                new QuizPackageEntry(null, "Цикл for", [new QuizPackageQuestion("Копия", QuestionType.OpenText, "3", [])])
            ]);

        var result = await service.Import(
            doc,
            new QuizPackageImportSelection(
                [0, 1],
                [],
                [
                    new PackageImportItemChoice(0, PackageImportAction.Overwrite, original.Id),
                    new PackageImportItemChoice(1, PackageImportAction.AddCopy)
                ]));

        var overwritten = await repo.GetById(original.Id);
        var copy = await repo.GetById(result.QuizIds[1]);

        Assert.Multiple(() =>
        {
            Assert.That(result.OverwrittenCount, Is.EqualTo(1));
            Assert.That(result.QuizIds[0], Is.EqualTo(original.Id));
            Assert.That(overwritten!.Code, Is.EqualTo("AB23CD"));
            Assert.That(overwritten.Mode, Is.EqualTo(QuizMode.Practice));
            Assert.That(overwritten.TimeLimitMinutes, Is.EqualTo(30));
            Assert.That(overwritten.MarkScaleId, Is.EqualTo(scaleId));
            Assert.That(overwritten.QuestionShuffle, Is.EqualTo(QuestionShuffle.None));
            Assert.That(overwritten.Questions[0].Prompt, Is.EqualTo("Обновлённый"));

            Assert.That(copy!.Id, Is.Not.EqualTo(original.Id));
            Assert.That(copy.Code, Is.Not.EqualTo(original.Code));
            Assert.That(copy.Title, Is.EqualTo("Цикл for (импорт 28.12)"));
            Assert.That(copy.Questions[0].Prompt, Is.EqualTo("Копия"));
        });

        Assert.ThrowsAsync<InvalidQuizException>(() => service.Import(
            doc,
            new QuizPackageImportSelection(
                [0],
                [],
                [new PackageImportItemChoice(0, PackageImportAction.Overwrite)])));

        Assert.ThrowsAsync<InvalidQuizException>(() => service.Import(
            doc,
            new QuizPackageImportSelection(
                [0, 1],
                [],
                [
                    new PackageImportItemChoice(0, PackageImportAction.Overwrite, original.Id),
                    new PackageImportItemChoice(1, PackageImportAction.Overwrite, original.Id)
                ])));
    }

    [Test]
    public async Task Import_AddCopyDeduplicatesAgainstAddInSameBatchRegardlessOfOrder()
    {
        var time = new StubTimeProvider(BaseTime);
        var repo = new FakeQuizRepository();
        var images = new FakeQuizImageRepository();
        var service = CreatePackageService(repo, images, time);

        var doc = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            BaseTime,
            [],
            [
                new QuizPackageEntry(null, "Цикл for", [new QuizPackageQuestion("Копия", QuestionType.OpenText, "1", [])]),
                new QuizPackageEntry(null, "Цикл for (импорт 28.12)", [new QuizPackageQuestion("Новый", QuestionType.OpenText, "2", [])])
            ]);

        var result = await service.Import(
            doc,
            new QuizPackageImportSelection(
                [0, 1],
                [],
                [
                    new PackageImportItemChoice(0, PackageImportAction.AddCopy),
                    new PackageImportItemChoice(1, PackageImportAction.Add)
                ]));

        var copy = await repo.GetById(result.QuizIds[0]);
        var added = await repo.GetById(result.QuizIds[1]);

        Assert.Multiple(() =>
        {
            Assert.That(added!.Title, Is.EqualTo("Цикл for (импорт 28.12)"));
            Assert.That(copy!.Title, Is.EqualTo("Цикл for (импорт 28.12, 2)"));
        });
    }

    [Test]
    public async Task Import_Sqlite_OverwritesMultipleQuizzesAndAddsCopyPreservingAttempts()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(BaseTime);
        Guid firstId;
        Guid secondId;
        Guid attemptId;

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var repo = new EfQuizRepository(db);

            var first = CreateQuiz(
                time,
                null,
                "Тест 1",
                QuizMode.Practice,
                20,
                QuestionShuffle.None,
                [SingleChoiceQuestion("Старый 1", "A", "B")]);
            var second = CreateQuiz(
                time,
                null,
                "Тест 2",
                QuizMode.Control,
                15,
                QuestionShuffle.All,
                [SingleChoiceQuestion("Старый 2", "C", "D")]);
            await repo.Add(first);
            await repo.Add(second);

            var attempt = QuizAttempt.Open(first.Id, "Иванов Иван", BaseTime.AddMinutes(-10))
                .WithEnsuredRun(db);
            db.QuizAttempts.Add(attempt);
            await db.SaveChangesAsync();

            firstId = first.Id;
            secondId = second.Id;
            attemptId = attempt.Id;
        }

        var doc = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            BaseTime,
            [],
            [
                new QuizPackageEntry(
                    null,
                    "Тест 1",
                    [new QuizPackageQuestion("Новый 1", QuestionType.SingleChoice, "", [new("X", true), new("Y", false)])]),
                new QuizPackageEntry(
                    null,
                    "Тест 2",
                    [new QuizPackageQuestion("Новый 2", QuestionType.SingleChoice, "", [new("M", true), new("N", false)])]),
                new QuizPackageEntry(
                    null,
                    "Тест 1",
                    [new QuizPackageQuestion("Копия 1", QuestionType.OpenText, "42", [])])
            ]);

        await using (var db = new SqliteQuizDbContext(options))
        {
            var repo = new EfQuizRepository(db);
            var service = CreatePackageService(repo, new EfQuizImageRepository(db), time);

            var analysis = await service.AnalyzeImport(doc);
            Assert.Multiple(() =>
            {
                Assert.That(analysis.Entries[0].Status, Is.EqualTo(PackageImportMatchStatus.Changed));
                Assert.That(analysis.Entries[0].OverwriteTargetId, Is.EqualTo(firstId));
                Assert.That(analysis.Entries[0].TargetHasAttempts, Is.True);

                Assert.That(analysis.Entries[1].Status, Is.EqualTo(PackageImportMatchStatus.Changed));
                Assert.That(analysis.Entries[1].OverwriteTargetId, Is.EqualTo(secondId));
                Assert.That(analysis.Entries[1].TargetHasAttempts, Is.False);
            });

            var result = await service.Import(
                doc,
                new QuizPackageImportSelection(
                    [0, 1, 2],
                    [],
                    [
                        new PackageImportItemChoice(0, PackageImportAction.Overwrite, firstId),
                        new PackageImportItemChoice(1, PackageImportAction.Overwrite, secondId),
                        new PackageImportItemChoice(2, PackageImportAction.AddCopy)
                    ]));

            Assert.That(result.OverwrittenCount, Is.EqualTo(2));
            Assert.That(result.QuizIds, Has.Count.EqualTo(3));
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var repo = new EfQuizRepository(db);
            var first = await repo.GetById(firstId);
            var second = await repo.GetById(secondId);
            var library = await repo.ListLibrary();
            var attempt = await db.QuizAttempts.FindAsync(attemptId);

            Assert.Multiple(() =>
            {
                Assert.That(first!.Questions.Single().Prompt, Is.EqualTo("Новый 1"));
                Assert.That(second!.Questions.Single().Prompt, Is.EqualTo("Новый 2"));
                Assert.That(library.Select(entry => entry.Title), Does.Contain("Тест 1 (импорт 28.12)"));
                Assert.That(attempt, Is.Not.Null);
                Assert.That(attempt!.FullName, Is.EqualTo("Иванов Иван"));
            });
        }
    }

    private static QuizPackageService CreatePackageService(
        IQuizRepository repo,
        IQuizImageRepository images,
        TimeProvider time) =>
        new(repo, images, new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);

    private static QuizAggregate CreateQuiz(
        TimeProvider time,
        Guid? folderId,
        string title,
        QuizMode mode,
        int timeLimit,
        QuestionShuffle shuffle,
        IReadOnlyList<Question> questions)
    {
        var quiz = QuizAggregate.Create(time, folderId, mode, timeLimit, markScaleId: null, shuffle);
        quiz.ReplaceContent(title, questions, time.GetUtcNow());
        return quiz;
    }

    private static Question OpenQuestion(
        string prompt,
        string answer,
        int points = 1,
        string? imageId = null,
        OpenTextRule? rule = null) =>
        Question.Create(
            Guid.NewGuid(),
            prompt,
            QuestionType.OpenText,
            answer,
            [],
            new QuestionOptions(points, imageId, rule));

    private static Question SingleChoiceQuestion(string prompt, string correct, string wrong) =>
        Question.Create(
            Guid.NewGuid(),
            prompt,
            QuestionType.SingleChoice,
            string.Empty,
            [
                Choice.Create(Guid.NewGuid(), correct, true),
                Choice.Create(Guid.NewGuid(), wrong, false)
            ]);
}
