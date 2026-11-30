using StepInDev.Quiz.Desktop.Hosting;

namespace StepInDev.Quiz.Desktop.Tests.Hosting;

[TestFixture]
public sealed class DesktopReviewServerTests
{
    [Test]
    public async Task EnsureStartedAsync_RetriesAfterFailedStart()
    {
        var attempts = 0;
        await using var server = new DesktopReviewServer(
            [],
            () =>
            {
                attempts++;
                if (attempts == 1)
                {
                    return Task.FromException(new InvalidOperationException("bind failed"));
                }

                return Task.CompletedTask;
            });

        var first = Assert.ThrowsAsync<InvalidOperationException>(() => server.EnsureStartedAsync());
        Assert.That(first!.Message, Is.EqualTo("bind failed"));

        Assert.DoesNotThrowAsync(() => server.EnsureStartedAsync());
        Assert.That(attempts, Is.EqualTo(2));
    }
}
