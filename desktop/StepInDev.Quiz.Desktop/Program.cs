using Avalonia;
using Microsoft.Extensions.DependencyInjection;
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

        ServiceProvider? services = null;
        DesktopWebServer? webServer = null;

        try
        {
            services = DesktopComposition.BuildServiceProvider();
            webServer = new DesktopWebServer(args);

            BuildAvaloniaApp()
                .AfterSetup(builder =>
                {
                    if (builder.Instance is App app)
                    {
                        app.Services = services;
                        app.WebServer = webServer;
                    }
                })
                .StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            if (webServer is not null)
            {
                webServer.StopAsync().GetAwaiter().GetResult();
            }

            services?.Dispose();
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
