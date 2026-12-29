using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class CrosswordTakingServiceTests
{
    [Test]
    public async Task GetStudentDocument_ReturnsNormalizedTitleAndPlacements()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeCrosswordRepository();
        var crossword = Crossword.Create("  ", folderId: null, SampleLayouts.CatAndCurrent(), time, "ABCDEF");
        await repository.Add(crossword);
        var taking = new CrosswordTakingService(repository);

        var document = await taking.GetStudentDocument("abcdef");

        Assert.That(document.Id, Is.EqualTo(crossword.Id.ToString()));
        Assert.That(document.Title, Is.EqualTo(CrosswordText.DisplayTitle(crossword.Title)));
        Assert.That(document.Rows, Is.EqualTo(3));
        Assert.That(document.Columns, Is.EqualTo(3));
        Assert.That(document.Across, Has.Count.EqualTo(1));
        Assert.That(document.Across[0].Number, Is.EqualTo(1));
        Assert.That(document.Across[0].Answer, Is.EqualTo("КОТ"));
        Assert.That(document.Across[0].Clue, Is.EqualTo("животное"));
        Assert.That(document.Down, Has.Count.EqualTo(1));
        Assert.That(document.Down[0].Answer, Is.EqualTo("ТОК"));
    }

    [Test]
    public void GetStudentDocument_UnknownCode_ThrowsNotFound()
    {
        var taking = new CrosswordTakingService(new FakeCrosswordRepository());

        var ex = Assert.ThrowsAsync<CrosswordNotFoundException>(() => taking.GetStudentDocument("ZZZZZZ"));

        Assert.That(ex!.Message, Is.EqualTo("Кроссворд с кодом «ZZZZZZ» не найден."));
        Assert.That(ex.Code, Is.EqualTo("ZZZZZZ"));
    }

    [Test]
    public void GetStudentDocument_FiveCharCode_ThrowsNotFound()
    {
        var taking = new CrosswordTakingService(new FakeCrosswordRepository());

        var ex = Assert.ThrowsAsync<CrosswordNotFoundException>(() => taking.GetStudentDocument("6A2K3"));

        Assert.That(ex!.Message, Is.EqualTo("Кроссворд с кодом «6A2K3» не найден."));
        Assert.That(ex.Code, Is.EqualTo("6A2K3"));
    }
}
