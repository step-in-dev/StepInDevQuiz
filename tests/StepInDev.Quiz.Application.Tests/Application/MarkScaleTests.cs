using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class MarkScaleTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void StarterBands_CoverEveryPercentWithoutGaps()
    {
        var bands = MarkScale.StarterBands;
        Assert.That(bands, Has.Count.EqualTo(9));
        MarkScale.EnsureValidThresholds(bands);
        Assert.That(bands[0].FromPercentInclusive, Is.EqualTo(0));
        Assert.That(
            MarkScale.ToPercentInclusive(bands.Select(b => b.FromPercentInclusive).ToArray(), bands.Count - 1),
            Is.EqualTo(100));

        var scale = MarkScale.Create(Guid.NewGuid(), MarkScale.StarterName, bands, Now);
        for (var pct = 0; pct <= 100; pct++)
        {
            Assert.That(scale.Resolve(pct), Is.Not.Null.And.Not.Empty, $"missing mark for {pct}%");
        }
    }

    [Test]
    public void Create_RejectsEmptyName()
    {
        var ex = Assert.Throws<InvalidQuizException>(() =>
            MarkScale.Create(Guid.NewGuid(), "  ", MarkScale.StarterBands, Now));
        Assert.That(ex!.Message, Is.EqualTo("Нужно название шкалы."));
    }

    [Test]
    public void Create_RejectsFewerThanTwoBands()
    {
        var ex = Assert.Throws<InvalidQuizException>(() =>
            MarkScale.Create(Guid.NewGuid(), "A", [new MarkScaleBand(0, "5")], Now));
        Assert.That(ex!.Message, Is.EqualTo("Добавьте хотя бы два диапазона с подписью отметки."));
    }

    [Test]
    public void Create_RejectsEmptyBands()
    {
        var ex = Assert.Throws<InvalidQuizException>(() =>
            MarkScale.Create(Guid.NewGuid(), "A", [], Now));
        Assert.That(ex!.Message, Is.EqualTo("Добавьте хотя бы два диапазона с подписью отметки."));
    }

    [Test]
    public void NormalizeBands_ClampsSortsDropsEmptyLabelsAndRepairsThresholds()
    {
        var bands = MarkScale.NormalizeBands(
        [
            new MarkScaleBand(90, " A "),
            new MarkScaleBand(50, "B"),
            new MarkScaleBand(0, "  "),
            new MarkScaleBand(-5, "C"),
            new MarkScaleBand(50, "D")
        ]);

        Assert.That(bands, Has.Count.EqualTo(4));
        Assert.That(bands[0].FromPercentInclusive, Is.EqualTo(0));
        Assert.That(bands[0].Label, Is.EqualTo("C"));
        Assert.That(bands.Select(b => b.FromPercentInclusive), Is.Ordered.Ascending);
        for (var i = 1; i < bands.Count; i++)
        {
            Assert.That(bands[i].FromPercentInclusive, Is.GreaterThan(bands[i - 1].FromPercentInclusive));
        }
    }

    [Test]
    public void NormalizeBands_TruncatesLabelToMaxLength()
    {
        var tooLong = new string('x', MarkScale.LabelMaxLength + 5);
        var bands = MarkScale.NormalizeBands([new MarkScaleBand(0, tooLong)]);

        Assert.That(bands, Has.Count.EqualTo(1));
        Assert.That(bands[0].Label, Has.Length.EqualTo(MarkScale.LabelMaxLength));
    }

    [Test]
    public void EnsureValidThresholds_ThrowsWhenFirstIsNotZero()
    {
        var ex = Assert.Throws<InvalidQuizException>(() =>
            MarkScale.EnsureValidThresholds(
            [
                new MarkScaleBand(10, "1"),
                new MarkScaleBand(50, "2")
            ]));
        Assert.That(ex!.Message, Does.Contain("некорректны"));
    }

    [Test]
    public void EnsureValidThresholds_ThrowsWhenNotStrictlyIncreasing()
    {
        var ex = Assert.Throws<InvalidQuizException>(() =>
            MarkScale.EnsureValidThresholds(
            [
                new MarkScaleBand(0, "1"),
                new MarkScaleBand(50, "2"),
                new MarkScaleBand(50, "3")
            ]));
        Assert.That(ex!.Message, Does.Contain("некорректны"));
    }

    [Test]
    public void ApplyFromEdit_CascadesNeighborsAndKeepsFirstZero()
    {
        var froms = new List<int> { 0, 20, 30, 50, 80 };

        MarkScale.ApplyFromEdit(froms, 2, 55);

        Assert.That(froms, Is.EqualTo((IEnumerable<int>)[0, 20, 55, 56, 80]));

        MarkScale.ApplyFromEdit(froms, 2, 15);

        Assert.That(froms[0], Is.EqualTo(0));
        Assert.That(froms[1], Is.EqualTo(14));
        Assert.That(froms[2], Is.EqualTo(15));
        Assert.That(froms, Is.Ordered.Ascending);
        Assert.That(froms.Distinct().Count(), Is.EqualTo(froms.Count));
    }

    [Test]
    public void ApplyFromEdit_ClampsWhenNotEnoughRoom()
    {
        var froms = new List<int> { 0, 20, 30, 50, 80 };

        MarkScale.ApplyFromEdit(froms, 1, 100);

        Assert.That(froms[0], Is.EqualTo(0));
        Assert.That(froms[^1], Is.LessThanOrEqualTo(100));
        Assert.That(froms.Distinct().Count(), Is.EqualTo(froms.Count));
        Assert.That(froms, Is.Ordered.Ascending);
        Assert.That(froms[1], Is.EqualTo(100 - (froms.Count - 1 - 1)));
    }

    [Test]
    public void FeasibleFromRange_NineBands_ReservesRoomForLaterThresholds()
    {
        const int bandCount = 9;

        Assert.That(MarkScale.FeasibleFromRange(0, bandCount), Is.EqualTo((0, 0)));
        Assert.That(MarkScale.FeasibleFromRange(6, bandCount), Is.EqualTo((6, 98)));
        Assert.That(MarkScale.FeasibleFromRange(7, bandCount), Is.EqualTo((7, 99)));
        Assert.That(MarkScale.FeasibleFromRange(8, bandCount), Is.EqualTo((8, 100)));
    }

    [Test]
    public void RepairThresholds_TrimsAboveMaxBandCount()
    {
        var froms = Enumerable.Range(0, MarkScale.MaxBandCount + 5).ToList();

        MarkScale.RepairThresholds(froms);

        Assert.That(froms, Has.Count.EqualTo(MarkScale.MaxBandCount));
        Assert.That(froms[0], Is.EqualTo(0));
        Assert.That(froms.Distinct().Count(), Is.EqualTo(froms.Count));
        Assert.That(froms, Is.Ordered.Ascending);
        Assert.That(froms[^1], Is.EqualTo(100));
    }

    [Test]
    public void Resolve_ReturnsMatchingLabel()
    {
        var scale = MarkScale.Create(
            Guid.NewGuid(),
            "ABC",
            [
                new MarkScaleBand(0, "F"),
                new MarkScaleBand(60, "C"),
                new MarkScaleBand(80, "A")
            ],
            Now);

        Assert.That(scale.Resolve(59), Is.EqualTo("F"));
        Assert.That(scale.Resolve(60), Is.EqualTo("C"));
        Assert.That(scale.Resolve(100), Is.EqualTo("A"));
    }

    [Test]
    public void Resolve_ClampsOutOfRangePercentage()
    {
        var scale = MarkScale.Create(
            Guid.NewGuid(),
            "OK",
            [
                new MarkScaleBand(0, "OK"),
                new MarkScaleBand(50, "Good")
            ],
            Now);

        Assert.That(scale.Resolve(-10), Is.EqualTo("OK"));
        Assert.That(scale.Resolve(150), Is.EqualTo("Good"));
    }

    [Test]
    public void ToPercentInclusive_UsesNextThresholdMinusOne()
    {
        var froms = new[] { 0, 60, 80 };

        Assert.That(MarkScale.ToPercentInclusive(froms, 0), Is.EqualTo(59));
        Assert.That(MarkScale.ToPercentInclusive(froms, 1), Is.EqualTo(79));
        Assert.That(MarkScale.ToPercentInclusive(froms, 2), Is.EqualTo(100));
    }

    [Test]
    public void NormalizeNameKey_MatchesOrdinalIgnoreCase()
    {
        var scale = MarkScale.Create(Guid.NewGuid(), "Scale", MarkScale.StarterBands, Now);
        Assert.That(scale.NameNormalized, Is.EqualTo("SCALE"));
        Assert.That(MarkScale.NormalizeNameKey("scale"), Is.EqualTo(scale.NameNormalized));
        Assert.That(MarkScale.NormalizeNameKey("Десятибалльная"), Is.EqualTo("ДЕСЯТИБАЛЛЬНАЯ"));
    }
}
