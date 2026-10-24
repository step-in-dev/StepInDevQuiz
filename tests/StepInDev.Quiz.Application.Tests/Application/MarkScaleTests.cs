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
        Assert.That(empty.Bands, Has.Count.EqualTo(11));
        Assert.That(MarkScale.Resolve(0, empty), Is.EqualTo("0"));
        Assert.That(MarkScale.Resolve(50, empty), Is.EqualTo("4"));
        Assert.That(MarkScale.Resolve(100, empty), Is.EqualTo("10"));
    }

    [Test]
    public void Empty_CoversEveryPercentWithoutGapsOrOverlaps()
    {
        var empty = MarkScalePreferences.Empty;
        empty.EnsureNoOverlaps();

        Assert.That(empty.Bands[0].MinPercentInclusive, Is.EqualTo(0));
        Assert.That(empty.Bands[^1].MaxPercentInclusive, Is.EqualTo(100));

        for (var pct = 0; pct <= 100; pct++)
        {
            Assert.That(MarkScale.Resolve(pct, empty), Is.Not.Null.And.Not.Empty, $"missing mark for {pct}%");
        }

        for (var i = 1; i < empty.Bands.Count; i++)
        {
            Assert.That(
                empty.Bands[i].MinPercentInclusive,
                Is.EqualTo(empty.Bands[i - 1].MaxPercentInclusive + 1));
        }
    }

    [Test]
    public void NormalizedAndValidated_RejectsEnabledEmptyBands()
    {
        var preferences = new MarkScalePreferences(Enabled: true, []);

        var ex = Assert.Throws<InvalidOperationException>(() => preferences.NormalizedAndValidated());
        Assert.That(ex!.Message, Does.Contain("хотя бы один диапазон"));
    }

    [Test]
    public void NormalizedAndValidated_RejectsOverlaps()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, 50, "1"),
                new MarkScaleBand(50, 100, "2")
            ]);

        Assert.Throws<InvalidOperationException>(() => preferences.NormalizedAndValidated());
    }

    [Test]
    public void NormalizedAndValidated_AllowsDisabledEmptyBands()
    {
        var preferences = new MarkScalePreferences(Enabled: false, []).NormalizedAndValidated();

        Assert.That(preferences.Enabled, Is.False);
        Assert.That(preferences.Bands, Is.Empty);
    }

    [Test]
    public void Normalized_ClampsSortsAndDropsEmptyLabels()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(90, 110, " A "),
                new MarkScaleBand(50, 40, "B"),
                new MarkScaleBand(0, 10, "  "),
                new MarkScaleBand(-5, 20, "C")
            ]).Normalized();

        Assert.That(preferences.Bands, Has.Count.EqualTo(3));
        Assert.That(preferences.Bands[0], Is.EqualTo(new MarkScaleBand(0, 20, "C")));
        Assert.That(preferences.Bands[1], Is.EqualTo(new MarkScaleBand(40, 50, "B")));
        Assert.That(preferences.Bands[2], Is.EqualTo(new MarkScaleBand(90, 100, "A")));
    }

    [Test]
    public void EnsureNoOverlaps_ThrowsForInclusiveOverlap()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, 50, "1"),
                new MarkScaleBand(50, 100, "2")
            ]).Normalized();

        var ex = Assert.Throws<InvalidOperationException>(() => preferences.EnsureNoOverlaps());
        Assert.That(ex!.Message, Does.Contain("не должны пересекаться"));
    }

    [Test]
    public void EnsureNoOverlaps_AllowsAdjacentRanges()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, 49, "1"),
                new MarkScaleBand(50, 100, "2")
            ]).Normalized();

        Assert.DoesNotThrow(() => preferences.EnsureNoOverlaps());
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
                new MarkScaleBand(0, 59, "F"),
                new MarkScaleBand(60, 79, "C"),
                new MarkScaleBand(80, 100, "A")
            ]);

        Assert.That(MarkScale.Resolve(59, preferences), Is.EqualTo("F"));
        Assert.That(MarkScale.Resolve(60, preferences), Is.EqualTo("C"));
        Assert.That(MarkScale.Resolve(100, preferences), Is.EqualTo("A"));
    }

    [Test]
    public void Resolve_Gap_ReturnsNull()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [
                new MarkScaleBand(0, 40, "1"),
                new MarkScaleBand(60, 100, "2")
            ]);

        Assert.That(MarkScale.Resolve(50, preferences), Is.Null);
    }

    [Test]
    public void Resolve_ClampsOutOfRangePercentage()
    {
        var preferences = new MarkScalePreferences(
            Enabled: true,
            [new MarkScaleBand(0, 100, "OK")]);

        Assert.That(MarkScale.Resolve(-10, preferences), Is.EqualTo("OK"));
        Assert.That(MarkScale.Resolve(150, preferences), Is.EqualTo("OK"));
    }
}
