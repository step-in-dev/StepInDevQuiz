using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Hosting.Tests;

public sealed class StudentHostFactory : IDisposable
{
    private readonly string _dbPath;
    private readonly string _contentRoot;
    private readonly WebApplication _app;

    public StudentHostFactory(Action<WebApplicationBuilder>? configureBuilder = null)
    {
        var id = Guid.NewGuid().ToString("N");
        _dbPath = Path.Combine(Path.GetTempPath(), $"quiz-host-tests-{id}.db");
        TestDatabaseTemplate.CopyTo(_dbPath);
        _contentRoot = Path.Combine(Path.GetTempPath(), $"quiz-host-tests-{id}");
        Directory.CreateDirectory(Path.Combine(_contentRoot, "wwwroot"));
        File.WriteAllText(
            Path.Combine(_contentRoot, "wwwroot", "favicon.svg"),
            """<svg xmlns="http://www.w3.org/2000/svg"></svg>""");

        _app = QuizWebHost.CreateForTests(
            $"Data Source={_dbPath}",
            _contentRoot,
            builder =>
            {
                builder.Logging.SetMinimumLevel(LogLevel.Warning);
                builder.WebHost.UseTestServer();
                builder.Services.AddTransient<IStartupFilter, AssignLoopbackRemoteIpStartupFilter>();
                builder.Services.AddSingleton<ReverseDnsLookup>(static (_, _) => Task.FromResult<string?>(null));
                configureBuilder?.Invoke(builder);
            },
            migrateDatabase: false);
        _app.StartAsync().GetAwaiter().GetResult();
    }

    public IServiceProvider Services => _app.Services;

    public string WwwRoot => Path.Combine(_contentRoot, "wwwroot");

    public HttpClient CreateClient() => _app.GetTestClient();

    public void Dispose()
    {
        _app.DisposeAsync().AsTask().GetAwaiter().GetResult();
        TryDelete(_dbPath);
        TryDelete(_dbPath + "-wal");
        TryDelete(_dbPath + "-shm");
        TryDeleteDirectory(_contentRoot);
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
