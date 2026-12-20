using System.Collections.Concurrent;
using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class DebounceGateTests
{
    [Test]
    public async Task RunAsync_PreservesSynchronizationContextAcrossSupersedingCalls()
    {
        var previous = SynchronizationContext.Current;
        var tracking = new TrackingSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(tracking);
        try
        {
            var gate = new DebounceGate();
            SynchronizationContext? startContext = null;
            SynchronizationContext? resumeContext = null;

            var first = gate.RunAsync(async cancellationToken =>
            {
                await Task.Delay(80, cancellationToken);
            });
            var second = gate.RunAsync(async cancellationToken =>
            {
                startContext = SynchronizationContext.Current;
                await Task.Delay(20, cancellationToken);
                resumeContext = SynchronizationContext.Current;
            });

            await IgnoreCancellation(first);
            await second;

            Assert.That(startContext, Is.SameAs(tracking));
            Assert.That(resumeContext, Is.SameAs(tracking));
            Assert.That(tracking.PostCount, Is.GreaterThan(0));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Test]
    public async Task RunAsync_SerializesAndCancelsSupersededRunsInRapidBurst()
    {
        var gate = new DebounceGate();
        var inFlight = 0;
        var maxInFlight = 0;
        var completed = new ConcurrentBag<int>();
        var canceled = 0;
        const int burst = 8;
        var tasks = new List<Task>();
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task? reentered = null;

        tasks.Add(gate.RunAsync(async cancellationToken =>
        {
            var current = Interlocked.Increment(ref inFlight);
            InterlockedMax(ref maxInFlight, current);
            try
            {
                cancellationToken.Register(() =>
                {
                    reentered = gate.RunAsync(cancellationToken => RunNumberedAsync(-1, cancellationToken));
                });
                firstStarted.TrySetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken);
                completed.Add(0);
            }
            finally
            {
                Interlocked.Decrement(ref inFlight);
            }
        }));

        await firstStarted.Task;
        tasks.Add(gate.RunAsync(cancellationToken => RunNumberedAsync(1, cancellationToken)));
        await IgnoreCancellation(tasks[0]);
        Assert.That(reentered, Is.Not.Null);

        for (var i = 2; i < burst; i++)
        {
            var n = i;
            tasks.Add(gate.RunAsync(cancellationToken => RunNumberedAsync(n, cancellationToken)));
        }

        tasks.Add(reentered!);
        foreach (var task in tasks)
        {
            try
            {
                await task;
            }
            catch (OperationCanceledException)
            {
                Interlocked.Increment(ref canceled);
            }
        }

        Assert.That(reentered, Is.Not.Null);
        Assert.That(completed.ToArray(), Is.EqualTo(new[] { burst - 1 }));
        Assert.That(canceled, Is.EqualTo(tasks.Count - 1));
        Assert.That(maxInFlight, Is.EqualTo(1));

        async Task RunNumberedAsync(int n, CancellationToken cancellationToken)
        {
            var current = Interlocked.Increment(ref inFlight);
            InterlockedMax(ref maxInFlight, current);
            try
            {
                await Task.Delay(20, cancellationToken);
                completed.Add(n);
            }
            finally
            {
                Interlocked.Decrement(ref inFlight);
            }
        }
    }

    private static async Task IgnoreCancellation(Task task)
    {
        try
        {
            await task;
        }
        catch (OperationCanceledException)
        {
            Assert.That(task.IsCanceled || task.IsFaulted, Is.True);
        }
    }

    private static void InterlockedMax(ref int target, int value)
    {
        var snapshot = Volatile.Read(ref target);
        while (value > snapshot)
        {
            var previous = Interlocked.CompareExchange(ref target, value, snapshot);
            if (previous == snapshot)
            {
                return;
            }

            snapshot = previous;
        }
    }

    private sealed class TrackingSynchronizationContext : SynchronizationContext
    {
        private int _postCount;

        public int PostCount => Volatile.Read(ref _postCount);

        public override void Post(SendOrPostCallback d, object? state)
        {
            Interlocked.Increment(ref _postCount);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var previous = Current;
                SetSynchronizationContext(this);
                try
                {
                    d(state);
                }
                finally
                {
                    SetSynchronizationContext(previous);
                }
            });
        }

        public override void Send(SendOrPostCallback d, object? state)
        {
            var previous = Current;
            SetSynchronizationContext(this);
            try
            {
                d(state);
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        }
    }
}
