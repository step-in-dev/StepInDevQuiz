using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizShardPartitionerTests
{
    [TestCase(6, 4, new[] { 3, 3 })]
    [TestCase(7, 4, new[] { 4, 3 })]
    [TestCase(8, 4, new[] { 4, 4 })]
    [TestCase(10, 4, new[] { 4, 3, 3 })]
    [TestCase(15, 4, new[] { 4, 4, 4, 3 })]
    [TestCase(20, 4, new[] { 4, 4, 4, 4, 4 })]
    [TestCase(30, 5, new[] { 5, 5, 5, 5, 5, 5 })]
    public void Partition_BalancesChunks(int total, int target, int[] expectedCounts)
    {
        var ranges = QuizShardPartitioner.Partition(total, target);

        Assert.That(ranges.Select(range => range.Count), Is.EqualTo(expectedCounts));
        Assert.That(ranges.Sum(range => range.Count), Is.EqualTo(total));
        Assert.That(ranges[0].StartIndex, Is.EqualTo(0));
        for (var index = 1; index < ranges.Count; index++)
        {
            Assert.That(ranges[index].StartIndex, Is.EqualTo(ranges[index - 1].StartIndex + ranges[index - 1].Count));
        }
    }

    [Test]
    public async Task RunBoundedAsync_PreservesOrderAndCapsConcurrency()
    {
        var current = 0;
        var peak = 0;
        var items = Enumerable.Range(0, 8).ToArray();

        var results = await QuizShardPartitioner.RunBoundedAsync(
            items,
            async (item, _, token) =>
            {
                var now = Interlocked.Increment(ref current);
                RaisePeak(ref peak, now);
                await Task.Delay(20, token);
                Interlocked.Decrement(ref current);
                return item * 10;
            },
            QuizShardPartitioner.MaxConcurrency,
            CancellationToken.None);

        Assert.That(results, Is.EqualTo(items.Select(item => item * 10)));
        Assert.That(peak, Is.LessThanOrEqualTo(QuizShardPartitioner.MaxConcurrency));
        Assert.That(QuizShardPartitioner.DraftChunkSize(20), Is.EqualTo(4));
        Assert.That(QuizShardPartitioner.DraftChunkSize(21), Is.EqualTo(5));
    }

    [Test]
    [CancelAfter(5000)]
    public async Task RunBoundedAsync_CancelsSiblingsOnFirstFailure()
    {
        var started = 0;
        var cancelled = 0;
        var items = new[] { 0, 1, 2 };

        var error = Assert.ThrowsAsync<InvalidOperationException>(
            () => QuizShardPartitioner.RunBoundedAsync(
                items,
                async (item, _, token) =>
                {
                    Interlocked.Increment(ref started);
                    if (item == 1)
                    {
                        await Task.Delay(30, token);
                        throw new InvalidOperationException("chunk failed");
                    }

                    try
                    {
                        await Task.Delay(Timeout.Infinite, token);
                    }
                    catch (OperationCanceledException)
                    {
                        Interlocked.Increment(ref cancelled);
                        throw;
                    }

                    return item;
                },
                QuizShardPartitioner.MaxConcurrency,
                CancellationToken.None));

        Assert.That(error!.Message, Is.EqualTo("chunk failed"));
        Assert.That(started, Is.EqualTo(3));
        Assert.That(cancelled, Is.EqualTo(2));
    }

    [Test]
    [CancelAfter(5000)]
    public async Task RunBoundedAsync_CancelsSiblingsOnTimeoutCancellation()
    {
        var cancelled = 0;
        var items = new[] { 0, 1, 2 };

        var error = Assert.ThrowsAsync<TaskCanceledException>(
            () => QuizShardPartitioner.RunBoundedAsync(
                items,
                async (item, _, token) =>
                {
                    if (item == 1)
                    {
                        await Task.Delay(30, token);
                        throw new TaskCanceledException("provider timed out");
                    }

                    try
                    {
                        await Task.Delay(Timeout.Infinite, token);
                    }
                    catch (OperationCanceledException)
                    {
                        Interlocked.Increment(ref cancelled);
                        throw;
                    }

                    return item;
                },
                QuizShardPartitioner.MaxConcurrency,
                CancellationToken.None));

        Assert.That(error!.Message, Is.EqualTo("provider timed out"));
        Assert.That(cancelled, Is.EqualTo(2));
    }

    private static void RaisePeak(ref int peak, int now)
    {
        int observed;
        do
        {
            observed = Volatile.Read(ref peak);
            if (now <= observed)
            {
                return;
            }
        }
        while (Interlocked.CompareExchange(ref peak, now, observed) != observed);
    }
}
