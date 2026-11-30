using Microsoft.AspNetCore.Builder;

namespace StepInDev.Quiz.Desktop.Hosting;

internal static class DesktopHostShutdown
{
    public static Task DisposeAsync(WebApplication host)
    {
        // The desktop lifetime leaves Avalonia's synchronization context on this
        // thread. Blocking on shutdown here deadlocks: Kestrel posts its stop
        // continuation back to that context, and the context can only run on
        // this thread.
        return Task.Run(async () =>
        {
            try
            {
                await host.StopAsync().ConfigureAwait(false);
            }
            finally
            {
                await host.DisposeAsync().ConfigureAwait(false);
            }
        });
    }
}
