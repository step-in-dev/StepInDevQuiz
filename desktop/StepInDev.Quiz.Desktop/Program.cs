using Avalonia;
using StepInDev.Quiz.Desktop.Hosting;

namespace StepInDev.Quiz.Desktop;

sealed class Program
{
    private const string MutexName = "StepInDev.Quiz.Desktop";

    private Program()
    {
    }

    [STAThread]
    public static void Main(string[] args)
    {
        var mutexOptions = new NamedWaitHandleOptions
        {
            CurrentUserOnly = true,
            CurrentSessionOnly = false,
        };
        using var mutex = new Mutex(initiallyOwned: true, MutexName, mutexOptions, out var createdNew);
        if (!createdNew)
        {
            return;
        }

        DesktopWebServer? webServer = null;
        DesktopReviewServer? reviewServer = null;

        try
        {
            // Show the UI first; DI + SQLite migrate run after MainWindow is visible.
            webServer = new DesktopWebServer(args);
            reviewServer = new DesktopReviewServer(args);

            BuildAvaloniaApp()
                .AfterSetup(builder =>
                {
                    if (builder.Instance is App app)
                    {
                        app.WebServer = webServer;
                        app.ReviewServer = reviewServer;
                    }
                })
                .StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            if (reviewServer is not null)
            {
                reviewServer.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }

            if (webServer is not null)
            {
                webServer.StopAsync().GetAwaiter().GetResult();
            }

            if (Avalonia.Application.Current is App { RootServices: { } services })
            {
                services.Dispose();
            }
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new X11PlatformOptions
            {
#pragma warning disable AVALONIA_X11_CSD // Opt-in to Avalonia 12 X11 client-side drawn decorations.
                EnableDrawnDecorations = true,
#pragma warning restore AVALONIA_X11_CSD
            })
#if AVALONIA_DEVTOOLS
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
