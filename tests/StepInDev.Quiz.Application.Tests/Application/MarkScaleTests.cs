using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class MarkScaleTests
{
    [Test]
    public void Empty_IsEnabledWithCompleteZeroToTenBands()
    {
        var empty = MarkScalePreferences.Empty;

        Assert.That(empty.Enabled, Is.True);
        Assert.That(empty.Bands, Has.Count.EqualTo(9));
        Assert.That(MarkScale.Resolve(0, empty), Is.EqualTo("0"));
        Assert.That(MarkScale.Resolve(1, empty), Is.EqualTo("3"));
        Assert.That(MarkScale.Resolve(50, empty), Is.EqualTo("5"));
        Assert.That(MarkScale.Resolve(100, empty), Is.EqualTo("10"));
    }

    [Test]
    public void Empty_CoversEveryPercentWithoutGaps()
    {
        var empty = MarkScalePreferences.Empty;
        empty.EnsureValidThresholds();

        Assert.That(empty.Bands[0].FromPercentInclusive, Is.EqualTo(0));
        Assert.That(MarkScalePreferences.ToPercentInclusive(
            empty.Bands.Select(b => b.FromPercentInclusive).ToArray(),
            empty.Bands.Count - 1), Is.EqualTo(100));

        for (var pct = 0; pct <= 100; pct++)
        {
            Assert.That(MarkScale.Resolve(pct, empty), Is.Not.Null.And.Not.Empty, $"missing mark for {pct}%");
        }

        for (var i = 1; i < empty.Bands.Count; i++)
        {
            Assert.That(
                empty.Bands[i].FromPercentInclusive,
                Is.GreaterThan(empty.Bands[i - 1].FromPercentInclusive));
        }
    }

    [Test]
    public void NormalizedAndValidated_RejectsEnabledEmptyBands()
    {
        var preferences = new MarkScalePreferences(Enabled: true, []);

        var ex = Assert.Throws<InvalidOperationException>(() => preferences.NormalizedAndValidated());
        Assert.That(ex!.Message, Does.Contain("хотя бы два диапазона"));
    }

    [Test]
    public void NormalizedAndValidated_RejectsEnabledSingleBand()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [new MarkScaleBand(0, "5")]);

        var ex = Assert.Throws<InvalidOperationException>(() => preferences.NormalizedAndValidated());
        Assert.That(ex!.Message, Does.Contain("хотя бы два диапазона"));
    }

    [Test]
    public void NormalizedAndValidated_AllowsDisabledEmptyBands()
    {
        var preferences = new MarkScalePreferences(Enabled: false, []).NormalizedAndValidated();

        Assert.That(preferences.Enabled, Is.False);
        Assert.That(preferences.Bands, Is.Empty);
    }

    [Test]
    public void Normalized_ClampsSortsDropsEmptyLabelsAndRepairsThresholds()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(90, " A "),
                new MarkScaleBand(50, "B"),
                new MarkScaleBand(0, "  "),
                new MarkScaleBand(-5, "C"),
                new MarkScaleBand(50, "D")
            ]).Normalized();

        Assert.That(preferences.Bands, Has.Count.EqualTo(4));
        Assert.That(preferences.Bands[0].FromPercentInclusive, Is.EqualTo(0));
        Assert.That(preferences.Bands[0].Label, Is.EqualTo("C"));
        Assert.That(preferences.Bands.Select(b => b.FromPercentInclusive), Is.Ordered.Ascending);
        for (var i = 1; i < preferences.Bands.Count; i++)
        {
            Assert.That(
                preferences.Bands[i].FromPercentInclusive,
                Is.GreaterThan(preferences.Bands[i - 1].FromPercentInclusive));
        }
    }

    [Test]
    public void Normalized_TruncatesLabelToMaxLength()
    {
        var tooLong = new string('x', MarkScalePreferences.LabelMaxLength + 5);
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [new MarkScaleBand(0, tooLong)]).Normalized();

        Assert.That(preferences.Bands, Has.Count.EqualTo(1));
        Assert.That(preferences.Bands[0].Label, Has.Length.EqualTo(MarkScalePreferences.LabelMaxLength));
        Assert.That(preferences.Bands[0].Label, Is.EqualTo(new string('x', MarkScalePreferences.LabelMaxLength)));
    }

    [Test]
    public void EnsureValidThresholds_ThrowsWhenFirstIsNotZero()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(10, "1"),
                new MarkScaleBand(50, "2")
            ]);

        var ex = Assert.Throws<InvalidOperationException>(() => preferences.EnsureValidThresholds());
        Assert.That(ex!.Message, Does.Contain("некорректны"));
    }

    [Test]
    public void EnsureValidThresholds_ThrowsWhenNotStrictlyIncreasing()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, "1"),
                new MarkScaleBand(50, "2"),
                new MarkScaleBand(50, "3")
            ]);

        var ex = Assert.Throws<InvalidOperationException>(() => preferences.EnsureValidThresholds());
        Assert.That(ex!.Message, Does.Contain("некорректны"));
    }

    [Test]
    public void EnsureValidThresholds_AllowsRepairedScale()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, "1"),
                new MarkScaleBand(50, "2")
            ]).Normalized();

        Assert.DoesNotThrow(() => preferences.EnsureValidThresholds());
    }

    [Test]
    public void ApplyFromEdit_CascadesNeighborsAndKeepsFirstZero()
    {
        var froms = new List<int> { 0, 20, 30, 50, 80 };

        MarkScalePreferences.ApplyFromEdit(froms, 2, 55);

        Assert.That(froms, Is.EqualTo((IEnumerable<int>)[0, 20, 55, 56, 80]));

        MarkScalePreferences.ApplyFromEdit(froms, 2, 15);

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

        MarkScalePreferences.ApplyFromEdit(froms, 1, 100);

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

        Assert.That(MarkScalePreferences.FeasibleFromRange(0, bandCount), Is.EqualTo((0, 0)));
        Assert.That(MarkScalePreferences.FeasibleFromRange(6, bandCount), Is.EqualTo((6, 98)));
        Assert.That(MarkScalePreferences.FeasibleFromRange(7, bandCount), Is.EqualTo((7, 99)));
        Assert.That(MarkScalePreferences.FeasibleFromRange(8, bandCount), Is.EqualTo((8, 100)));
    }

    [Test]
    public void RepairThresholds_TrimsAboveMaxBandCount()
    {
        var froms = Enumerable.Range(0, MarkScalePreferences.MaxBandCount + 5).ToList();

        MarkScalePreferences.RepairThresholds(froms);

        Assert.That(froms, Has.Count.EqualTo(MarkScalePreferences.MaxBandCount));
        Assert.That(froms[0], Is.EqualTo(0));
        Assert.That(froms.Distinct().Count(), Is.EqualTo(froms.Count));
        Assert.That(froms, Is.Ordered.Ascending);
        Assert.That(froms[^1], Is.EqualTo(100));
    }

    [Test]
    public void Resolve_WhenDisabled_ReturnsNull()
    {
        var preferences = MarkScalePreferences.Empty with { Enabled = false };

        Assert.That(MarkScale.Resolve(95, preferences), Is.Null);
    }

    [Test]
    public void Resolve_ReturnsMatchingLabel()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, "F"),
                new MarkScaleBand(60, "C"),
                new MarkScaleBand(80, "A")
            ]);

        Assert.That(MarkScale.Resolve(59, preferences), Is.EqualTo("F"));
        Assert.That(MarkScale.Resolve(60, preferences), Is.EqualTo("C"));
        Assert.That(MarkScale.Resolve(100, preferences), Is.EqualTo("A"));
    }

    [Test]
    public void Resolve_ClampsOutOfRangePercentage()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [new MarkScaleBand(0, "OK")]);

        Assert.That(MarkScale.Resolve(-10, preferences), Is.EqualTo("OK"));
        Assert.That(MarkScale.Resolve(150, preferences), Is.EqualTo("OK"));
    }

    [Test]
    public void ToPercentInclusive_UsesNextThresholdMinusOne()
    {
        var froms = new[] { 0, 60, 80 };

        Assert.That(MarkScalePreferences.ToPercentInclusive(froms, 0), Is.EqualTo(59));
        Assert.That(MarkScalePreferences.ToPercentInclusive(froms, 1), Is.EqualTo(79));
        Assert.That(MarkScalePreferences.ToPercentInclusive(froms, 2), Is.EqualTo(100));
    }
}
