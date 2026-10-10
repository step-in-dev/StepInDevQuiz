using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Avalonia;
using Microsoft.AspNetCore.Builder;
using StepInDev.Quiz.Hosting;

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
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            return;
        }

        WebApplication? host = null;
        var listenUrl = string.Empty;
        var hostStatus = "Остановлен";

        try
        {
            host = QuizWebHost.Create(args, QuizHostKind.Desktop);
            host.StartAsync().GetAwaiter().GetResult();
            listenUrl = FormatListenUrl(QuizWebHost.GetListenAddresses(host));
            hostStatus = "Запущен";
        }
        catch (Exception ex)
        {
            hostStatus = $"Ошибка: {ex.Message}";
        }

        try
        {
            BuildAvaloniaApp()
                .AfterSetup(builder =>
                {
                    if (builder.Instance is App app)
                    {
                        app.Services = host?.Services;
                        app.ListenUrl = listenUrl;
                        app.HostStatus = hostStatus;
                    }
                })
                .StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            if (host is not null)
            {
                StopHost(host);
            }
        }
    }

    private static void StopHost(WebApplication host)
    {
        // The desktop lifetime leaves Avalonia's synchronization context on this
        // thread. Blocking on shutdown here deadlocks: Kestrel posts its stop
        // continuation back to that context, and the context can only run on
        // this thread.
        Task.Run(async () =>
        {
            try
            {
                await host.StopAsync().ConfigureAwait(false);
            }
            finally
            {
                await host.DisposeAsync().ConfigureAwait(false);
            }
        }).GetAwaiter().GetResult();
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();

    private static string FormatListenUrl(IReadOnlyCollection<string> addresses)
    {
        var port = QuizWebHost.DesktopListenPort;
        foreach (var address in addresses)
        {
            var normalized = address
                .Replace("*", "localhost", StringComparison.Ordinal)
                .Replace("0.0.0.0", "localhost", StringComparison.Ordinal)
                .Replace("[::]", "localhost", StringComparison.Ordinal);

            if (Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
            {
                port = uri.Port;
                break;
            }
        }

#pragma warning disable S5332 // Desktop LAN hosting for students on the local network.
        return $"http://{GetLanIPv4()}:{port}";
#pragma warning restore S5332
    }

    private static string GetLanIPv4()
    {
        foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (networkInterface.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }

            if (networkInterface.NetworkInterfaceType is NetworkInterfaceType.Loopback)
            {
                continue;
            }

            foreach (var address in networkInterface.GetIPProperties().UnicastAddresses.Select(item => item.Address))
            {
                if (address.AddressFamily == AddressFamily.InterNetwork
                    && !IPAddress.IsLoopback(address))
                {
                    return address.ToString();
                }
            }
        }

        return IPAddress.Loopback.ToString();
    }
}
