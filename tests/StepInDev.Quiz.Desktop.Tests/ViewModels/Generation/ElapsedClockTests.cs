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

    [Test]
    public void Start_RaisesPropertyChangedOnTimerTicks_AndStopsAfterStop()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            var time = new FakeTimeProvider();
            using var clock = new ElapsedClock(time);
            var textChanges = 0;
            clock.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(ElapsedClock.Text))
                {
                    textChanges++;
                }
            };

            clock.Start();
            var afterStart = textChanges;
            Assert.That(afterStart, Is.GreaterThan(0));

            time.Advance(TimeSpan.FromSeconds(1));
            Assert.That(textChanges, Is.GreaterThan(afterStart));
            var afterFirstTick = textChanges;

            time.Advance(TimeSpan.FromSeconds(1));
            Assert.That(textChanges, Is.GreaterThan(afterFirstTick));

            clock.Stop();
            var afterStop = textChanges;
            Assert.That(afterStop, Is.GreaterThan(afterFirstTick));

            time.Advance(TimeSpan.FromSeconds(5));
            Assert.That(textChanges, Is.EqualTo(afterStop));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Test]
    public void Start_WithSynchronizationContext_PostsPropertyChanged()
    {
        var previous = SynchronizationContext.Current;
        var sync = new RecordingSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(sync);
        try
        {
            var time = new FakeTimeProvider();
            using var clock = new ElapsedClock(time);
            var notifications = 0;
            clock.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(ElapsedClock.Text))
                {
                    notifications++;
                }
            };

            clock.Start();
            notifications = 0;
            time.Advance(TimeSpan.FromSeconds(1));

            Assert.That(sync.PostCount, Is.GreaterThan(0));
            Assert.That(notifications, Is.EqualTo(0), "Callback should be posted, not applied inline.");

            sync.Drain();
            Assert.That(notifications, Is.EqualTo(1));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private sealed class RecordingSynchronizationContext : SynchronizationContext
    {
        private readonly Queue<(SendOrPostCallback Callback, object? State)> _queue = new();

        public int PostCount { get; private set; }

        public override void Post(SendOrPostCallback d, object? state)
        {
            PostCount++;
            _queue.Enqueue((d, state));
        }

        public void Drain()
        {
            while (_queue.Count > 0)
            {
                var (callback, state) = _queue.Dequeue();
                callback(state);
            }
        }
    }
}
