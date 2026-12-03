using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

public sealed class KestrelStudentHostFactory : IDisposable
{
    private const string PlayerBuildHint =
        "cd frontend/stepindev-quiz-player && corepack npm run build";

    private static readonly string[] PlayerDistFiles =
    [
        "player.iife.js",
        "shell.css",
        "page-chrome.css"
    ];

    private readonly string _dbPath;
    private readonly string _contentRoot;
    private readonly WebApplication _app;

    public KestrelStudentHostFactory()
    {
        var dist = RequirePlayerDist();
        var id = Guid.NewGuid().ToString("N");
        _dbPath = Path.Combine(Path.GetTempPath(), $"quiz-host-e2e-{id}.db");
        _contentRoot = Path.Combine(Path.GetTempPath(), $"quiz-host-e2e-{id}");
        var wwwroot = Path.Combine(_contentRoot, "wwwroot");
        Directory.CreateDirectory(wwwroot);
        foreach (var fileName in PlayerDistFiles)
        {
            File.Copy(Path.Combine(dist, fileName), Path.Combine(wwwroot, fileName), overwrite: true);
        }

        File.WriteAllText(
            Path.Combine(wwwroot, "favicon.svg"),
            """<svg xmlns="http://www.w3.org/2000/svg"></svg>""");

        _app = QuizWebHost.CreateForTests(
            $"Data Source={_dbPath}",
            _contentRoot,
            builder =>
            {
                builder.Logging.SetMinimumLevel(LogLevel.Warning);
                builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
            });
        _app.StartAsync().GetAwaiter().GetResult();
        BaseAddress = ResolveBaseAddress(_app);
    }

    public IServiceProvider Services => _app.Services;

    public string BaseAddress { get; }

    public static void EnsurePlayerDist() => RequirePlayerDist();

    public void Dispose()
    {
        _app.DisposeAsync().AsTask().GetAwaiter().GetResult();
        TryDelete(_dbPath);
        TryDelete(_dbPath + "-wal");
        TryDelete(_dbPath + "-shm");
        TryDeleteDirectory(_contentRoot);
    }

    private static string RequirePlayerDist()
    {
        var dist = FindPlayerDist();
        if (dist is not null && PlayerDistFiles.All(fileName => File.Exists(Path.Combine(dist, fileName))))
        {
            return dist;
        }

        Assert.Fail(PlayerBuildHint);
        return string.Empty;
    }

    private static string? FindPlayerDist()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (!File.Exists(Path.Combine(dir.FullName, "StepInDev.Quiz.sln")))
                {
                    continue;
                }

                return Path.Combine(dir.FullName, "frontend", "stepindev-quiz-player", "dist");
            }
        }

        return null;
    }

    private static string ResolveBaseAddress(WebApplication app)
    {
        var listenUrl = QuizWebHost.GetListenAddresses(app)
            .Select(NormalizeListenUrl)
            .FirstOrDefault(url => url is not null);
        if (listenUrl is null)
        {
            throw new InvalidOperationException("Не удалось определить адрес тестового хоста.");
        }

        return listenUrl;
    }

    private static string? NormalizeListenUrl(string address)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (uri.Host is "0.0.0.0" or "[::]" or "::")
        {
            var builder = new UriBuilder(uri) { Host = "127.0.0.1" };
            return builder.Uri.GetLeftPart(UriPartial.Authority);
        }

        return uri.GetLeftPart(UriPartial.Authority);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException ex)
        {
            Debug.WriteLine(ex);
        }
    }
}
