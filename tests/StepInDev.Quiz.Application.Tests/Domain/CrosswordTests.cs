using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class CrosswordTests
{
    [Test]
    public void Create_AssignsValidJoinCode()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

        var crossword = Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time);

        Assert.That(JoinCode.IsValid(crossword.Code), Is.True);
        Assert.That(crossword.Title, Is.EqualTo("Кот"));
        Assert.That(crossword.CreatedAt, Is.EqualTo(time.UtcNow));
        Assert.That(crossword.UpdatedAt, Is.EqualTo(time.UtcNow));
    }

    [Test]
    public void Create_WithExplicitCode_UsesNormalizedValue()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

        var crossword = Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "  abcdef  ");

        Assert.That(crossword.Code, Is.EqualTo("ABCDEF"));
    }

    [TestCase("ABC0OI")]
    [TestCase("28TR5")]
    public void Create_WithInvalidCode_Throws(string code)
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));

        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, code));

        Assert.That(ex!.Message, Is.EqualTo("Некорректный код кроссворда."));
    }

    [Test]
    public void Update_ReplacesTitleAndLayout_KeepsCode()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var crossword = Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "ABCDEF");
        time.UtcNow = time.UtcNow.AddMinutes(5);

        crossword.Update("Информатика", SampleLayouts.CatAndCurrent(), time.UtcNow);

        Assert.That(crossword.Title, Is.EqualTo("Информатика"));
        Assert.That(crossword.Layout.PlacedCount, Is.EqualTo(2));
        Assert.That(crossword.Code, Is.EqualTo("ABCDEF"));
        Assert.That(crossword.UpdatedAt, Is.EqualTo(time.UtcNow));
    }

    [Test]
    public void Update_EmptyLayout_Throws()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var crossword = Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time);

        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            crossword.Update("Кот", CrosswordLayout.FromPlacements(0, 0, []), time.UtcNow));

        Assert.That(ex!.Message, Is.EqualTo("Нужно хотя бы одно слово."));
        Assert.That(crossword.Layout.PlacedCount, Is.EqualTo(1));
    }

    [Test]
    public void RegenerateCode_AssignsNewValidCode()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var crossword = Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "ABCDEF");
        time.UtcNow = time.UtcNow.AddMinutes(1);

        crossword.RegenerateCode(time.UtcNow);

        Assert.That(crossword.Code, Is.Not.EqualTo("ABCDEF"));
        Assert.That(JoinCode.IsValid(crossword.Code), Is.True);
        Assert.That(crossword.UpdatedAt, Is.EqualTo(time.UtcNow));
    }
}
