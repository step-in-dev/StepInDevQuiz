using System.IO.Compression;
using System.Text;
using System.Text.Json;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Tests.Support;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizPackageServiceTests
{
    private static readonly string[] AlgebraGeometryFolderNames = ["Алгебра 7", "Геометрия 7"];

    private static readonly string[] FirstAndRootTitles = ["Первый", "Корень"];

    private static readonly JsonSerializerOptions PackageJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    [Test]
    public async Task ExportImport_RoundTripsMultiFolderStructureAndRemintsIds()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var source = new FakeQuizRepository();
        var quizService = new QuizService(source, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var folders = new QuizFolderService(source, time);
        var package = new QuizPackageService(source, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);

        var algebraId = await folders.Create("Алгебра 7");
        var geometryId = await folders.Create("Геометрия 7");
        var algebraQuizId = await quizService.Create(algebraId);
        var geometryQuizId = await quizService.Create(geometryId);
        var rootQuizId = await quizService.Create();

        var algebraQuestionId = Guid.NewGuid();
        var algebraCorrectId = Guid.NewGuid();
        var algebraWrongId = Guid.NewGuid();
        await quizService.Save(new QuizContent(
            algebraQuizId,
            "Сложение",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    algebraQuestionId,
                    "2 + 2?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        new ChoiceContent(algebraCorrectId, "4", true),
                        new ChoiceContent(algebraWrongId, "5", false)
                    ],
                    4)
            ]));

        await quizService.Save(new QuizContent(
            geometryQuizId,
            "Углы",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Прямой угол",
                    QuestionType.OpenText,
                    "90",
                    [])
            ]));

        await quizService.Save(new QuizContent(
            rootQuizId,
            "Корень",
            "AAAA2B",
            time.UtcNow,
            time.UtcNow,
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Шаги",
                    QuestionType.Order,
                    string.Empty,
                    [
                        new ChoiceContent(Guid.NewGuid(), "Один", false),
                        new ChoiceContent(Guid.NewGuid(), "Два", false),
                        new ChoiceContent(Guid.NewGuid(), "Три", false)
                    ])
            ]));

        var bytes = await package.Export(
            [algebraQuizId, geometryQuizId, rootQuizId],
            ["Алгебра 7", "Геометрия 7"]);

        AssertZipContainsOnlyPackageJson(bytes);

        var target = new FakeQuizRepository();
        var targetPackage = new QuizPackageService(target, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        await using var stream = new MemoryStream(bytes);
        var document = targetPackage.Read(stream);
        var imported = await targetPackage.Import(document, SelectAll(document));

        Assert.That(imported.QuizIds, Has.Count.EqualTo(3));
        Assert.That(imported.QuizIds, Does.Not.Contain(algebraQuizId));
        Assert.That(imported.QuizIds, Does.Not.Contain(geometryQuizId));
        Assert.That(imported.QuizIds, Does.Not.Contain(rootQuizId));

        var targetFolders = await target.ListFolders();
        Assert.That(targetFolders.Select(folder => folder.Name), Is.EquivalentTo(AlgebraGeometryFolderNames));

        var targetQuizzes = new QuizService(target, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var library = await targetQuizzes.ListLibrary();
        Assert.That(library, Has.Count.EqualTo(3));

        var algebraFolder = targetFolders.Single(folder => folder.Name == "Алгебра 7");
        var geometryFolder = targetFolders.Single(folder => folder.Name == "Геометрия 7");
        var algebraEntry = library.Single(item => item.Title == "Сложение");
        var geometryEntry = library.Single(item => item.Title == "Углы");
        var rootEntry = library.Single(item => item.Title == "Корень");

        Assert.That(algebraEntry.FolderId, Is.EqualTo(algebraFolder.Id));
        Assert.That(geometryEntry.FolderId, Is.EqualTo(geometryFolder.Id));
        Assert.That(rootEntry.FolderId, Is.Null);

        var algebraLoaded = await targetQuizzes.GetById(algebraEntry.Id);
        Assert.That(algebraLoaded.Questions, Has.Count.EqualTo(1));
        Assert.That(algebraLoaded.Questions[0].Id, Is.Not.EqualTo(algebraQuestionId));
        Assert.That(algebraLoaded.Questions[0].Prompt, Is.EqualTo("2 + 2?"));
        Assert.That(algebraLoaded.Questions[0].Choices[0].Id, Is.Not.EqualTo(algebraCorrectId));
        Assert.That(algebraLoaded.Questions[0].Choices[0].Text, Is.EqualTo("4"));
        Assert.That(algebraLoaded.Questions[0].Choices[0].IsCorrect, Is.True);
        Assert.That(algebraLoaded.Questions[0].Points, Is.EqualTo(4));

        var geometryLoaded = await targetQuizzes.GetById(geometryEntry.Id);
        Assert.That(geometryLoaded.Questions[0].AcceptedAnswer, Is.EqualTo("90"));
        Assert.That(geometryLoaded.Questions[0].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public async Task Import_MissingPointsDefaultsToOne()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var json = """
            {
              "format": "stepindev.quiz.package",
              "version": 1,
              "exportedAt": "2026-10-10T12:00:00+00:00",
              "folders": [],
              "quizzes": [
                {
                  "folderName": null,
                  "title": "Без баллов",
                  "questions": [
                    {
                      "prompt": "2 + 2?",
                      "type": "SingleChoice",
                      "acceptedAnswer": "",
                      "choices": [
                        { "text": "4", "isCorrect": true },
                        { "text": "5", "isCorrect": false }
                      ]
                    }
                  ]
                }
              ]
            }
            """;
        var repository = new FakeQuizRepository();
        var service = new QuizPackageService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        await using var stream = new MemoryStream(ZipRawJson(json));
        var document = service.Read(stream);
        var imported = await service.Import(document, SelectAll(document));

        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var loaded = await quizService.GetById(imported.QuizIds[0]);
        Assert.That(loaded.Questions[0].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public async Task Import_AppliesNewQuizDefaults()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var json =
            """
            {
              "format": "stepindev.quiz.package",
              "version": 1,
              "exportedAt": "2026-10-10T12:00:00+00:00",
              "folders": [],
              "quizzes": [
                {
                  "folderName": null,
                  "title": "Импорт",
                  "questions": [
                    {
                      "prompt": "2 + 2?",
                      "type": "SingleChoice",
                      "acceptedAnswer": "",
                      "choices": [
                        { "text": "4", "isCorrect": true },
                        { "text": "5", "isCorrect": false }
                      ]
                    }
                  ]
                }
              ]
            }
            """;
        var repository = new FakeQuizRepository();
        var defaults = new FakeNewQuizDefaultsStore(
            new NewQuizDefaults(QuizMode.Practice, 18, QuestionShuffle.None));
        var scaleId = Guid.Parse("a1111111-1111-4111-8111-111111111111");
        var markScales = new FakeMarkScaleRepository(
            MarkScale.Create(
                scaleId,
                MarkScale.StarterName,
                MarkScale.StarterBands,
                time.GetUtcNow(),
                isDefaultForNewQuizzes: true));
        var service = new QuizPackageService(repository, new FakeQuizImageRepository(), markScales, defaults, time);
        await using var stream = new MemoryStream(ZipRawJson(json));
        var document = service.Read(stream);
        var imported = await service.Import(document, SelectAll(document));

        var quizService = new QuizService(repository, new FakeQuizImageRepository(), markScales, defaults, time);
        var loaded = await quizService.GetById(imported.QuizIds[0]);
        Assert.That(loaded.Mode, Is.EqualTo(QuizMode.Practice));
        Assert.That(loaded.TimeLimitMinutes, Is.EqualTo(18));
        Assert.That(loaded.QuestionShuffle, Is.EqualTo(QuestionShuffle.None));
        Assert.That(loaded.MarkScaleId, Is.EqualTo(scaleId));
    }

    [TestCase(0)]
    [TestCase(6)]
    [TestCase(-1)]
    public async Task Import_OutOfRangePointsDefaultsToOne(int points)
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var json = $$"""
            {
              "format": "stepindev.quiz.package",
              "version": 1,
              "exportedAt": "2026-10-10T12:00:00+00:00",
              "folders": [],
              "quizzes": [
                {
                  "folderName": null,
                  "title": "Плохие баллы",
                  "questions": [
                    {
                      "prompt": "2 + 2?",
                      "type": "SingleChoice",
                      "acceptedAnswer": "",
                      "points": {{points}},
                      "choices": [
                        { "text": "4", "isCorrect": true },
                        { "text": "5", "isCorrect": false }
                      ]
                    }
                  ]
                }
              ]
            }
            """;
        var repository = new FakeQuizRepository();
        var service = new QuizPackageService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        await using var stream = new MemoryStream(ZipRawJson(json));
        var document = service.Read(stream);
        var imported = await service.Import(document, SelectAll(document));

        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var loaded = await quizService.GetById(imported.QuizIds[0]);
        Assert.That(loaded.Questions[0].Points, Is.EqualTo(QuizLimits.DefaultQuestionPoints));
    }

    [Test]
    public async Task Import_CreatesEmptyFolderWhenSelected()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var document = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            time.UtcNow,
            ["Пустая папка"],
            []);

        var repository = new FakeQuizRepository();
        var service = new QuizPackageService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var result = await service.Import(
            document,
            new QuizPackageImportSelection([], ["Пустая папка"]));

        Assert.That(result.QuizIds, Is.Empty);
        var folders = await repository.ListFolders();
        Assert.That(folders, Has.Count.EqualTo(1));
        Assert.That(folders[0].Name, Is.EqualTo("Пустая папка"));
    }

    [Test]
    public async Task Import_SkipsEmptyFolderWhenNotSelected()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var document = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            time.UtcNow,
            ["Пустая папка"],
            [
                new QuizPackageEntry(
                    null,
                    "Корень",
                    [
                        new QuizPackageQuestion(
                            "1?",
                            QuestionType.SingleChoice,
                            string.Empty,
                            [
                                new QuizPackageChoice("1", true),
                                new QuizPackageChoice("2", false)
                            ])
                    ])
            ]);

        var repository = new FakeQuizRepository();
        var service = new QuizPackageService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var result = await service.Import(document, new QuizPackageImportSelection([0], []));

        Assert.That(result.QuizIds, Has.Count.EqualTo(1));
        var folders = await repository.ListFolders();
        Assert.That(folders, Is.Empty);
    }

    [Test]
    public async Task Import_SelectiveIndexesSkipUncheckedQuizzes()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var document = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            time.UtcNow,
            ["Алгебра 7"],
            [
                new QuizPackageEntry(
                    "Алгебра 7",
                    "Первый",
                    [
                        new QuizPackageQuestion(
                            "1?",
                            QuestionType.SingleChoice,
                            string.Empty,
                            [
                                new QuizPackageChoice("1", true),
                                new QuizPackageChoice("2", false)
                            ])
                    ]),
                new QuizPackageEntry(
                    "Алгебра 7",
                    "Второй",
                    [
                        new QuizPackageQuestion(
                            "2?",
                            QuestionType.SingleChoice,
                            string.Empty,
                            [
                                new QuizPackageChoice("2", true),
                                new QuizPackageChoice("3", false)
                            ])
                    ]),
                new QuizPackageEntry(
                    null,
                    "Корень",
                    [
                        new QuizPackageQuestion(
                            "3?",
                            QuestionType.OpenText,
                            "ok",
                            [])
                    ])
            ]);

        var repository = new FakeQuizRepository();
        var service = new QuizPackageService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var result = await service.Import(document, new QuizPackageImportSelection([0, 2], []));

        Assert.That(result.QuizIds, Has.Count.EqualTo(2));
        var library = await repository.ListLibrary();
        Assert.That(library.Select(item => item.Title), Is.EquivalentTo(FirstAndRootTitles));
        Assert.That(library.Any(item => item.Title == "Второй"), Is.False);
    }

    [Test]
    public async Task Import_ReusesExistingFolderByName()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var folders = new QuizFolderService(repository, time);
        var existingId = await folders.Create("Алгебра 7");

        var document = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            time.UtcNow,
            ["Алгебра 7"],
            [
                new QuizPackageEntry(
                    "Алгебра 7",
                    "Импорт",
                    [
                        new QuizPackageQuestion(
                            "1+1?",
                            QuestionType.SingleChoice,
                            string.Empty,
                            [
                                new QuizPackageChoice("2", true),
                                new QuizPackageChoice("3", false)
                            ])
                    ])
            ]);

        var service = new QuizPackageService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var result = await service.Import(document, SelectAll(document));

        var listed = await repository.ListFolders();
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].Id, Is.EqualTo(existingId));

        var library = await repository.ListLibrary();
        Assert.That(library, Has.Count.EqualTo(1));
        Assert.That(library[0].FolderId, Is.EqualTo(existingId));
        Assert.That(result.QuizIds, Has.Count.EqualTo(1));
    }

    [Test]
    public void Read_RejectsUnknownFormat()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var document = new QuizPackageDocument(
            "other.format",
            QuizPackageService.FormatVersion,
            time.UtcNow,
            [],
            [new QuizPackageEntry(null, "A", [])]);

        var service = new QuizPackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        using var stream = new MemoryStream(ZipDocument(document));

        var ex = Assert.Throws<InvalidQuizException>(() => service.Read(stream));
        Assert.That(ex!.Message, Does.Contain("формат"));
    }

    [Test]
    public void Read_RejectsUnsupportedVersion()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var document = new QuizPackageDocument(
            QuizPackageService.FormatId,
            99,
            time.UtcNow,
            [],
            [new QuizPackageEntry(null, "A", [])]);

        var service = new QuizPackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        using var stream = new MemoryStream(ZipDocument(document));

        var ex = Assert.Throws<InvalidQuizException>(() => service.Read(stream));
        Assert.That(ex!.Message, Does.Contain("верси"));
    }

    [Test]
    public void Read_RejectsEmptyPackage()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var document = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            time.UtcNow,
            [],
            []);

        var service = new QuizPackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        using var stream = new MemoryStream(ZipDocument(document));

        var ex = Assert.Throws<InvalidQuizException>(() => service.Read(stream));
        Assert.That(ex!.Message, Does.Contain("пуст"));
    }

    [Test]
    public void Read_RejectsMissingPackageJson()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("readme.txt");
            using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
            writer.Write("nope");
        }

        memory.Position = 0;
        var service = new QuizPackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var ex = Assert.Throws<InvalidQuizException>(() => service.Read(memory));
        Assert.That(ex!.Message, Does.Contain("package.json"));
    }

    [Test]
    public void Read_RejectsNonZip()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var service = new QuizPackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("not a zip"));

        Assert.Throws<InvalidQuizException>(() => service.Read(stream));
    }

    [Test]
    public void Import_RejectsEmptySelection()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var document = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            time.UtcNow,
            ["Папка"],
            [new QuizPackageEntry(null, "A", [])]);

        var service = new QuizPackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var ex = Assert.ThrowsAsync<InvalidQuizException>(async () =>
            await service.Import(document, new QuizPackageImportSelection([], [])));
        Assert.That(ex!.Message, Does.Contain("импорт"));
    }

    [Test]
    public void Import_RejectsOutOfRangeIndex()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var document = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            time.UtcNow,
            [],
            [new QuizPackageEntry(null, "A", [])]);

        var service = new QuizPackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var ex = Assert.ThrowsAsync<InvalidQuizException>(async () =>
            await service.Import(document, new QuizPackageImportSelection([1], [])));
        Assert.That(ex!.Message, Does.Contain("Индекс"));
    }

    [Test]
    public async Task Export_RejectsEmptySelection()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var service = new QuizPackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);

        var ex = Assert.ThrowsAsync<InvalidQuizException>(async () => await service.Export([], []));
        Assert.That(ex!.Message, Does.Contain("экспорт"));
    }

    [Test]
    public void Read_RejectsMissingReferencedImageEntry()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var imagePath = $"images/{new string('a', 64)}.png";
        var document = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            time.UtcNow,
            [],
            [
                new QuizPackageEntry(
                    null,
                    "С картинкой",
                    [
                        new QuizPackageQuestion(
                            "Что на рисунке?",
                            QuestionType.OpenText,
                            "пиксель",
                            [],
                            Image: imagePath)
                    ])
            ]);

        var service = new QuizPackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        using var stream = new MemoryStream(ZipDocument(document));

        var ex = Assert.Throws<InvalidQuizException>(() => service.Read(stream));
        Assert.That(ex!.Message, Does.Contain(imagePath));
    }

    [Test]
    public void Read_IgnoresUnreferencedImageEntries()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var document = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            time.UtcNow,
            [],
            [
                new QuizPackageEntry(
                    null,
                    "Без картинки",
                    [
                        new QuizPackageQuestion(
                            "2+2?",
                            QuestionType.OpenText,
                            "4",
                            [])
                    ])
            ]);

        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var jsonEntry = archive.CreateEntry(QuizPackageService.PackageEntryName);
            using (var writer = new StreamWriter(jsonEntry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                writer.Write(JsonSerializer.Serialize(document, PackageJsonOptions));
            }

            var junk = archive.CreateEntry("images/orphan.bin");
            using var junkStream = junk.Open();
            junkStream.Write(new byte[3 * 1024 * 1024]);
        }

        memory.Position = 0;
        var service = new QuizPackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var read = service.Read(memory);

        Assert.That(read.Images, Is.Empty);
    }

    [Test]
    public void Read_RejectsOversizedReferencedImageEntry()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var imagePath = $"images/{new string('b', 64)}.png";
        var document = new QuizPackageDocument(
            QuizPackageService.FormatId,
            QuizPackageService.FormatVersion,
            time.UtcNow,
            [],
            [
                new QuizPackageEntry(
                    null,
                    "Огромная",
                    [
                        new QuizPackageQuestion(
                            "Что на рисунке?",
                            QuestionType.OpenText,
                            "пиксель",
                            [],
                            Image: imagePath)
                    ])
            ]);

        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var jsonEntry = archive.CreateEntry(QuizPackageService.PackageEntryName);
            using (var writer = new StreamWriter(jsonEntry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                writer.Write(JsonSerializer.Serialize(document, PackageJsonOptions));
            }

            var imageEntry = archive.CreateEntry(imagePath);
            using var imageStream = imageEntry.Open();
            imageStream.Write(new byte[QuizLimits.MaxImageBytes + 1]);
        }

        memory.Position = 0;
        var service = new QuizPackageService(new FakeQuizRepository(), new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var ex = Assert.Throws<InvalidQuizException>(() => service.Read(memory));
        Assert.That(ex!.Message, Does.Contain("2 МБ"));
    }

    [Test]
    public async Task ExportImport_RoundTripsQuestionImage()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var source = new FakeQuizRepository();
        var sourceImages = new FakeQuizImageRepository();
        var quizService = new QuizService(source, sourceImages, new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var imageService = new QuizImageService(sourceImages, time);
        var package = new QuizPackageService(source, sourceImages, new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);

        var stored = await imageService.Store(TestImages.TinyPng);
        var quizId = await quizService.Create();
        var existing = await quizService.GetById(quizId);
        await quizService.Save(existing with
        {
            Title = "С картинкой",
            Questions =
            [
                new QuestionContent(
                    Guid.NewGuid(),
                    "Что на рисунке?",
                    QuestionType.OpenText,
                    "пиксель",
                    [],
                    ImageId: stored.Id)
            ]
        });

        var bytes = await package.Export([quizId], []);
        await using var stream = new MemoryStream(bytes);
        var document = package.Read(stream);
        Assert.That(document.Version, Is.EqualTo(QuizPackageService.FormatVersion));
        Assert.That(document.Quizzes[0].Questions[0].Image, Does.StartWith("images/"));
        Assert.That(document.Images, Is.Not.Empty);

        var target = new FakeQuizRepository();
        var targetImages = new FakeQuizImageRepository();
        var targetPackage = new QuizPackageService(target, targetImages, new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var imported = await targetPackage.Import(document, SelectAll(document));
        var loaded = await new QuizService(target, targetImages, new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time).GetById(imported.QuizIds[0]);

        Assert.That(loaded.Questions[0].ImageId, Is.EqualTo(stored.Id));
        Assert.That(await targetImages.Exists(stored.Id), Is.True);
    }

    private static QuizPackageImportSelection SelectAll(QuizPackageDocument document)
    {
        var quizzes = document.Quizzes ?? [];
        var indexes = Enumerable.Range(0, quizzes.Count).ToList();
        var folders = (document.Folders ?? [])
            .Select(name => name?.Trim() ?? string.Empty)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return new QuizPackageImportSelection(indexes, folders);
    }

    private static void AssertZipContainsOnlyPackageJson(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        Assert.That(archive.Entries, Has.Count.EqualTo(1));
        Assert.That(archive.Entries[0].FullName, Is.EqualTo(QuizPackageService.PackageEntryName));
    }

    private static byte[] ZipDocument(QuizPackageDocument document)
    {
        var json = JsonSerializer.Serialize(document, PackageJsonOptions);
        return ZipRawJson(json);
    }

    private static byte[] ZipRawJson(string json)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(QuizPackageService.PackageEntryName);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write(json);
        }

        return memory.ToArray();
    }
}
