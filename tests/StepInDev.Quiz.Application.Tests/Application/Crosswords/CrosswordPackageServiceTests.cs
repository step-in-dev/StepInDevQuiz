using System.Text;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class CrosswordPackageServiceTests
{
    private static readonly string[] ExpectedImportedFolders = ["7 класс"];

    [Test]
    public async Task ExportImport_RoundTripsFolderAndLayout()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var source = new FakeCrosswordRepository();
        var folders = new CrosswordFolderService(source, time);
        var service = new CrosswordService(source, time);
        var package = new CrosswordPackageService(source, time);

        var folderId = await folders.Create("7 класс");
        var id = await service.Create("Информатика", folderId, SampleLayouts.CatAndCurrent());
        var original = await service.GetById(id);

        var bytes = await package.Export([id], ["7 класс"]);
        var document = package.Read(new MemoryStream(bytes));
        var selection = new CrosswordPackageImportSelection([0], ["7 класс"]);

        var target = new FakeCrosswordRepository();
        var imported = await new CrosswordPackageService(target, time).Import(document, selection);
        var loaded = await new CrosswordService(target, time).GetById(imported.CrosswordIds[0]);

        Assert.That(imported.CrosswordIds, Has.Count.EqualTo(1));
        Assert.That(imported.FolderNames, Is.EqualTo(ExpectedImportedFolders));
        Assert.That(loaded.Title, Is.EqualTo("Информатика"));
        Assert.That(loaded.Layout.Rows, Is.EqualTo(original.Layout.Rows));
        Assert.That(loaded.Layout.Columns, Is.EqualTo(original.Layout.Columns));
        Assert.That(loaded.Layout.Placements, Is.EqualTo(original.Layout.Placements));
        Assert.That(loaded.Layout.EntryOrder, Is.EqualTo(original.Layout.EntryOrder));
        Assert.That(loaded.Id, Is.Not.EqualTo(id));
    }

    [Test]
    public async Task ExportImport_RoundTripsEntryOrderWhenItDiffersFromAcrossThenDown()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var source = new FakeCrosswordRepository();
        var service = new CrosswordService(source, time);
        var package = new CrosswordPackageService(source, time);

        var layout = SampleLayouts.CatAndCurrent(SampleLayouts.TokThenKot);
        var id = await service.Create("Информатика", folderId: null, layout);

        var bytes = await package.Export([id], []);
        var document = package.Read(new MemoryStream(bytes));

        var target = new FakeCrosswordRepository();
        var imported = await new CrosswordPackageService(target, time).Import(
            document,
            new CrosswordPackageImportSelection([0], []));
        var loaded = await new CrosswordService(target, time).GetById(imported.CrosswordIds[0]);

        Assert.That(loaded.Layout.EntryOrder, Is.EqualTo(SampleLayouts.TokThenKot));
        Assert.That(
            CrosswordInputParser.FormatLayout(loaded.Layout),
            Is.EqualTo("ТОК — электричество" + Environment.NewLine + "КОТ — животное"));
    }

    [Test]
    public async Task Import_LegacyPackageWithoutEntryOrder_FallsBackToAcrossThenDown()
    {
        const string json = """
            {
              "format": "stepindev.crossword.package",
              "version": 1,
              "exportedAt": "2026-10-10T12:00:00Z",
              "folders": [],
              "crosswords": [
                {
                  "title": "Кот",
                  "rows": 3,
                  "columns": 3,
                  "placements": [
                    {
                      "number": 1,
                      "row": 0,
                      "column": 0,
                      "direction": "across",
                      "answer": "КОТ",
                      "clue": "животное"
                    },
                    {
                      "number": 2,
                      "row": 0,
                      "column": 2,
                      "direction": "down",
                      "answer": "ТОК",
                      "clue": "электричество"
                    }
                  ]
                }
              ]
            }
            """;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var target = new FakeCrosswordRepository();
        var package = new CrosswordPackageService(target, time);
        var document = package.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));
        var imported = await package.Import(document, new CrosswordPackageImportSelection([0], []));
        var loaded = await new CrosswordService(target, time).GetById(imported.CrosswordIds[0]);

        Assert.That(loaded.Layout.EntryOrder, Is.EqualTo(SampleLayouts.KotThenTok));
        Assert.That(
            CrosswordInputParser.FormatLayout(loaded.Layout),
            Is.EqualTo("КОТ — животное" + Environment.NewLine + "ТОК — электричество"));
    }

    [Test]
    public void Read_WrongFormat_Throws()
    {
        var json = """
            {
              "format": "stepindev.quiz.package",
              "version": 1,
              "exportedAt": "2026-10-10T12:00:00Z",
              "folders": [],
              "crosswords": []
            }
            """;
        var service = new CrosswordPackageService(
            new FakeCrosswordRepository(),
            new StubTimeProvider(DateTimeOffset.UtcNow));

        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            service.Read(new MemoryStream(Encoding.UTF8.GetBytes(json))));
        Assert.That(ex!.Message, Is.EqualTo("Неизвестный формат пакета кроссвордов."));
    }

    [Test]
    public void Read_WrongVersion_Throws()
    {
        var json = """
            {
              "format": "stepindev.crossword.package",
              "version": 99,
              "exportedAt": "2026-10-10T12:00:00Z",
              "folders": ["А"],
              "crosswords": []
            }
            """;
        var service = new CrosswordPackageService(
            new FakeCrosswordRepository(),
            new StubTimeProvider(DateTimeOffset.UtcNow));

        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            service.Read(new MemoryStream(Encoding.UTF8.GetBytes(json))));
        Assert.That(ex!.Message, Is.EqualTo("Неподдерживаемая версия пакета (99)."));
    }

    [Test]
    public void Import_HandEditedBadLayout_NamesTheCrossword()
    {
        const string json = """
            {
              "format": "stepindev.crossword.package",
              "version": 1,
              "exportedAt": "2026-10-10T12:00:00Z",
              "folders": [],
              "crosswords": [
                {
                  "title": "Сломанный",
                  "rows": 1,
                  "columns": 2,
                  "placements": [
                    {
                      "number": 1,
                      "row": 0,
                      "column": 0,
                      "direction": "across",
                      "answer": "КОТ",
                      "clue": "животное"
                    }
                  ]
                }
              ]
            }
            """;
        var package = new CrosswordPackageService(
            new FakeCrosswordRepository(),
            new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero)));

        var document = package.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));
        var ex = Assert.ThrowsAsync<InvalidCrosswordException>(async () =>
            await package.Import(document, new CrosswordPackageImportSelection([0], [])));

        Assert.That(
            ex!.Message,
            Is.EqualTo("Не удалось импортировать кроссворд «Сломанный»: Слово «КОТ» выходит за пределы сетки."));
    }

    [Test]
    public void Import_EmptyGrid_NamesTheCrossword()
    {
        const string json = """
            {
              "format": "stepindev.crossword.package",
              "version": 1,
              "exportedAt": "2026-10-10T12:00:00Z",
              "folders": [],
              "crosswords": [
                {
                  "title": "Пустой",
                  "rows": 0,
                  "columns": 0,
                  "placements": []
                }
              ]
            }
            """;
        var package = new CrosswordPackageService(
            new FakeCrosswordRepository(),
            new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero)));

        var document = package.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));
        var ex = Assert.ThrowsAsync<InvalidCrosswordException>(async () =>
            await package.Import(document, new CrosswordPackageImportSelection([0], [])));

        Assert.That(
            ex!.Message,
            Is.EqualTo("Не удалось импортировать кроссворд «Пустой»: Нужно хотя бы одно слово."));
    }

    [Test]
    public void Read_OverSizeCap_Throws()
    {
        var oversized = new MemoryStream(new byte[CrosswordLimits.MaxPackageBytes + 1]);
        var service = new CrosswordPackageService(
            new FakeCrosswordRepository(),
            new StubTimeProvider(DateTimeOffset.UtcNow));

        var ex = Assert.Throws<InvalidCrosswordException>(() => service.Read(oversized));
        Assert.That(ex!.Message, Is.EqualTo("Файл пакета слишком большой."));
    }

    [Test]
    public void Read_OptionalPackageMetadata_DeserializesAndIgnoresUnknownPackageId()
    {
        const string json = """
            {
              "format": "stepindev.crossword.package",
              "version": 1,
              "exportedAt": "2026-12-29T16:49:00Z",
              "packageId": "informatics-rb-crosswords",
              "packageTitle": "Информатика 6–8 классы — все кроссворды",
              "packageVersion": "v1.2.0",
              "folders": ["Информатика 6 класс"],
              "crosswords": []
            }
            """;
        var service = new CrosswordPackageService(
            new FakeCrosswordRepository(),
            new StubTimeProvider(DateTimeOffset.UtcNow));

        var document = service.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));

        Assert.Multiple(() =>
        {
            Assert.That(document.PackageTitle, Is.EqualTo("Информатика 6–8 классы — все кроссворды"));
            Assert.That(document.PackageVersion, Is.EqualTo("v1.2.0"));
            Assert.That(document.ExportedAt, Is.EqualTo(new DateTimeOffset(2026, 12, 29, 16, 49, 0, TimeSpan.Zero)));
        });
    }

    [Test]
    public async Task Read_LegacyPackageWithoutMetadata_LeavesFieldsNull_AndExportOmitsThem()
    {
        const string json = """
            {
              "format": "stepindev.crossword.package",
              "version": 1,
              "exportedAt": "2026-10-10T12:00:00Z",
              "folders": ["6 класс"],
              "crosswords": []
            }
            """;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var repo = new FakeCrosswordRepository();
        var service = new CrosswordService(repo, time);
        var package = new CrosswordPackageService(repo, time);

        var legacy = package.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));
        var id = await service.Create("Кроссворд", folderId: null, SampleLayouts.CatAndCurrent());
        var exportedBytes = await package.Export([id], []);
        var exportedJson = Encoding.UTF8.GetString(exportedBytes);

        Assert.Multiple(() =>
        {
            Assert.That(legacy.PackageTitle, Is.Null);
            Assert.That(legacy.PackageVersion, Is.Null);
            Assert.That(exportedJson, Does.Not.Contain("packageTitle"));
            Assert.That(exportedJson, Does.Not.Contain("packageVersion"));
        });
    }
}
