using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class TakeCodeShareActionsTests
{
    [Test]
    public async Task CopyTextAsync_WhenCopySucceeds_Notifies()
    {
        string? copied = null;
        var notified = new List<string>();

        await TakeCodeShareActions.CopyTextAsync(
            "AAAA2B",
            text =>
            {
                copied = text;
                return Task.FromResult(true);
            },
            notified.Add,
            "Код скопирован");

        Assert.That(copied, Is.EqualTo("AAAA2B"));
        Assert.That(notified, Has.Count.EqualTo(1));
        Assert.That(notified[0], Is.EqualTo("Код скопирован"));
    }

    [Test]
    public async Task CopyTextAsync_WhenCopyFails_DoesNotNotify()
    {
        var notified = new List<string>();

        await TakeCodeShareActions.CopyTextAsync(
            "AAAA2B",
            _ => Task.FromResult(false),
            notified.Add,
            "Код скопирован");

        Assert.That(notified, Is.Empty);
    }
}
