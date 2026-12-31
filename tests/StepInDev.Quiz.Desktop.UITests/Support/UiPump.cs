using System.Diagnostics.CodeAnalysis;
using Avalonia.Threading;

namespace StepInDev.Quiz.Desktop.UITests.Support;

internal static class UiPump
{
    /// <summary>
    /// AvaloniaTest runs on the UI thread; <c>await Task.Delay</c> deadlocks.
    /// Sleep so thread-pool timers can fire, then pump dispatcher continuations.
    /// </summary>
    [SuppressMessage(
        "Major Code Smell",
        "S2925:Do not use Thread.Sleep in a test",
        Justification = "AvaloniaTest is UI-thread-bound; Sleep+RunJobs is the safe way to let Task.Delay animation steps complete.")]
    public static void Until(Func<bool> condition, TimeSpan timeout)
    {
        Dispatcher.UIThread.RunJobs();
        var deadline = DateTime.UtcNow + timeout;
        while (!condition() && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(4);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.That(condition(), Is.True, $"Condition was not met within {timeout}");
    }

    [SuppressMessage(
        "Major Code Smell",
        "S2925:Do not use Thread.Sleep in a test",
        Justification = "AvaloniaTest is UI-thread-bound; Sleep+RunJobs advances delay-based UI work.")]
    public static void For(TimeSpan duration)
    {
        var deadline = DateTime.UtcNow + duration;
        while (DateTime.UtcNow < deadline)
        {
            Thread.Sleep(16);
            Dispatcher.UIThread.RunJobs();
        }
    }
}
