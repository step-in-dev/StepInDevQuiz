using Microsoft.Extensions.Time.Testing;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class ElapsedClockTests
{
    [Test]
    public void Start_AdvancesText_AndStopFreezes()
    {
        var time = new FakeTimeProvider();
        using var clock = new ElapsedClock(time);

        Assert.That(clock.Text, Is.EqualTo("0:00"));

        clock.Start();
        Assert.That(clock.Text, Is.EqualTo("0:00"));

        time.Advance(TimeSpan.FromSeconds(1));
        Assert.That(clock.Text, Is.EqualTo("0:01"));

        time.Advance(TimeSpan.FromSeconds(64));
        Assert.That(clock.Text, Is.EqualTo("1:05"));

        clock.Stop();
        var frozen = clock.Text;
        time.Advance(TimeSpan.FromSeconds(10));
        Assert.That(clock.Text, Is.EqualTo(frozen));
    }
}
