using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class CrosswordPackageImportConflictTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task AnalyzeImport_ClassifiesNewIdenticalLegacyAndChanged()
    {
        var time = new StubTimeProvider(BaseTime);
        var repo = new FakeCrosswordRepository();
        var service = new CrosswordPackageService(repo, time);

        var folder = CrosswordFolder.Create("7 класс", time);
        await repo.AddFolder(folder);
        var defaultLayout = SampleLayouts.CatAndCurrent();
        var existing = Crossword.Create("Информатика", folder.Id, defaultLayout, time);
        await repo.Add(existing);

        var changedOrder = SampleLayouts.CatAndCurrent(SampleLayouts.TokThenKot);
        var doc = new CrosswordPackageDocument(
            CrosswordPackageService.FormatId,
            CrosswordPackageService.FormatVersion,
            BaseTime,
            ["7 класс"],
            [
                new CrosswordPackageEntry("7 класс", "Информатика", defaultLayout.Rows, defaultLayout.Columns, defaultLayout.Placements, EntryOrder: null),
                new CrosswordPackageEntry("7 класс", "Информатика", changedOrder.Rows, changedOrder.Columns, changedOrder.Placements, changedOrder.EntryOrder),
                new CrosswordPackageEntry(null, "Новый", defaultLayout.Rows, defaultLayout.Columns, defaultLayout.Placements)
            ]);

        var analysis = await service.AnalyzeImport(doc);

        Assert.That(analysis.ExistingFolderNames, Does.Contain("7 класс"));
        Assert.Multiple(() =>
        {
            Assert.That(analysis.Entries[0].Status, Is.EqualTo(PackageImportMatchStatus.Identical));

            Assert.That(analysis.Entries[1].Status, Is.EqualTo(PackageImportMatchStatus.Changed));
            Assert.That(analysis.Entries[1].OverwriteTargetId, Is.EqualTo(existing.Id));
            Assert.That(analysis.Entries[1].TargetHasAttempts, Is.False);

            Assert.That(analysis.Entries[2].Status, Is.EqualTo(PackageImportMatchStatus.New));
        });
    }

    [Test]
    public async Task AnalyzeImport_MultipleTitleMatches_DisablesOverwrite()
    {
        var time = new StubTimeProvider(BaseTime);
        var repo = new FakeCrosswordRepository();
        var service = new CrosswordPackageService(repo, time);

        var firstLayout = SampleLayouts.CatAndCurrent();
        var secondLayout = SampleLayouts.CatAndCurrent(SampleLayouts.TokThenKot);
        await repo.Add(Crossword.Create("Слова", null, firstLayout, time));
        await repo.Add(Crossword.Create("Слова", null, secondLayout, time));

        var thirdPlacements = firstLayout.Placements
            .Select(placement => placement.Answer == "КОТ"
                ? placement with { Clue = "домашнее животное" }
                : placement)
            .ToList();
        var doc = new CrosswordPackageDocument(
            CrosswordPackageService.FormatId,
            CrosswordPackageService.FormatVersion,
            BaseTime,
            [],
            [
                new CrosswordPackageEntry(null, "Слова", firstLayout.Rows, firstLayout.Columns, thirdPlacements)
            ]);

        var analysis = await service.AnalyzeImport(doc);

        Assert.Multiple(() =>
        {
            Assert.That(analysis.Entries[0].Status, Is.EqualTo(PackageImportMatchStatus.Changed));
            Assert.That(analysis.Entries[0].OverwriteTargetId, Is.Null);
        });
    }

    [Test]
    public async Task Import_AddCopyAndOverwrite_PreserveIdentityAndUpdateLayout()
    {
        var time = new StubTimeProvider(BaseTime);
        var repo = new FakeCrosswordRepository();
        var service = new CrosswordPackageService(repo, time);

        var originalLayout = SampleLayouts.CatAndCurrent();
        var original = Crossword.Create("Слова", folderId: null, originalLayout, time, code: "XY45ZW");
        await repo.Add(original);

        var updatedPlacements = originalLayout.Placements
            .Select(placement => placement.Answer == "КОТ"
                ? placement with { Clue = "пушистое животное" }
                : placement)
            .ToList();
        var doc = new CrosswordPackageDocument(
            CrosswordPackageService.FormatId,
            CrosswordPackageService.FormatVersion,
            BaseTime,
            [],
            [
                new CrosswordPackageEntry(null, "Слова", originalLayout.Rows, originalLayout.Columns, updatedPlacements),
                new CrosswordPackageEntry(null, "Слова", originalLayout.Rows, originalLayout.Columns, originalLayout.Placements)
            ]);

        var result = await service.Import(
            doc,
            new CrosswordPackageImportSelection(
                [0, 1],
                [],
                [
                    new PackageImportItemChoice(0, PackageImportAction.Overwrite, original.Id),
                    new PackageImportItemChoice(1, PackageImportAction.AddCopy)
                ]));

        var overwritten = await repo.GetById(original.Id);
        var copy = await repo.GetById(result.CrosswordIds[1]);

        Assert.Multiple(() =>
        {
            Assert.That(result.OverwrittenCount, Is.EqualTo(1));
            Assert.That(overwritten!.Id, Is.EqualTo(original.Id));
            Assert.That(overwritten.Code, Is.EqualTo("XY45ZW"));
            Assert.That(
                overwritten.Layout.Placements.First(p => p.Answer == "КОТ").Clue,
                Is.EqualTo("пушистое животное"));

            Assert.That(copy!.Id, Is.Not.EqualTo(original.Id));
            Assert.That(copy.Code, Is.Not.EqualTo(original.Code));
            Assert.That(copy.Title, Is.EqualTo("Слова (импорт 28.12)"));
            Assert.That(
                copy.Layout.Placements.First(p => p.Answer == "КОТ").Clue,
                Is.EqualTo("животное"));
        });

        Assert.ThrowsAsync<InvalidCrosswordException>(() => service.Import(
            doc,
            new CrosswordPackageImportSelection(
                [0],
                [],
                [new PackageImportItemChoice(0, PackageImportAction.Overwrite)])));

        Assert.ThrowsAsync<InvalidCrosswordException>(() => service.Import(
            doc,
            new CrosswordPackageImportSelection(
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
        var repo = new FakeCrosswordRepository();
        var service = new CrosswordPackageService(repo, time);
        var layout = SampleLayouts.CatAndCurrent();

        var doc = new CrosswordPackageDocument(
            CrosswordPackageService.FormatId,
            CrosswordPackageService.FormatVersion,
            BaseTime,
            [],
            [
                new CrosswordPackageEntry(null, "Слова", layout.Rows, layout.Columns, layout.Placements),
                new CrosswordPackageEntry(null, "Слова (импорт 28.12)", layout.Rows, layout.Columns, layout.Placements)
            ]);

        var result = await service.Import(
            doc,
            new CrosswordPackageImportSelection(
                [0, 1],
                [],
                [
                    new PackageImportItemChoice(0, PackageImportAction.AddCopy),
                    new PackageImportItemChoice(1, PackageImportAction.Add)
                ]));

        var copy = await repo.GetById(result.CrosswordIds[0]);
        var added = await repo.GetById(result.CrosswordIds[1]);

        Assert.Multiple(() =>
        {
            Assert.That(added!.Title, Is.EqualTo("Слова (импорт 28.12)"));
            Assert.That(copy!.Title, Is.EqualTo("Слова (импорт 28.12, 2)"));
        });
    }
}
