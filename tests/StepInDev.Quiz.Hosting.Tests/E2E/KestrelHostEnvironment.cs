using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

internal sealed class KestrelHostEnvironment : IDisposable
{
    private const string PlayerBuildHint =
        "cd frontend/stepindev-quiz-player && corepack npm run build";

    private static readonly string[] PlayerDistFiles =
    [
        "player.iife.js",
        "player.iife.js.gz",
        "shell.css",
        "page-chrome.css"
    ];

    public KestrelHostEnvironment(string prefix = "quiz-host-e2e")
    {
        var dist = RequirePlayerDist();
        var id = Guid.NewGuid().ToString("N");
        DbPath = Path.Combine(Path.GetTempPath(), $"{prefix}-{id}.db");
        TestDatabaseTemplate.CopyTo(DbPath);
        ContentRoot = Path.Combine(Path.GetTempPath(), $"{prefix}-{id}");
        var wwwroot = Path.Combine(ContentRoot, "wwwroot");
        Directory.CreateDirectory(wwwroot);
        foreach (var fileName in PlayerDistFiles)
        {
            File.Copy(Path.Combine(dist, fileName), Path.Combine(wwwroot, fileName), overwrite: true);
        }

        File.WriteAllText(
            Path.Combine(wwwroot, "favicon.svg"),
            """<svg xmlns="http://www.w3.org/2000/svg"></svg>""");
    }

    public string DbPath { get; }

    public string ContentRoot { get; }

    public static void EnsurePlayerDist() => RequirePlayerDist();

    public static string ResolveBaseAddress(WebApplication app)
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

    public void Dispose()
    {
        TryDelete(DbPath);
        TryDelete(DbPath + "-wal");
        TryDelete(DbPath + "-shm");
        TryDeleteDirectory(ContentRoot);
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
