using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

public sealed class KestrelStudentHostFactory : IDisposable
{
    private readonly KestrelHostEnvironment _environment;
    private readonly WebApplication _app;

    public KestrelStudentHostFactory()
    {
        _environment = new KestrelHostEnvironment();
        _app = QuizWebHost.CreateForTests(
            $"Data Source={_environment.DbPath}",
            _environment.ContentRoot,
            builder =>
            {
                builder.Logging.SetMinimumLevel(LogLevel.Warning);
                builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
                builder.Services.AddSingleton<ReverseDnsLookup>(static (_, _) => Task.FromResult<string?>(null));
            },
            migrateDatabase: false);
        _app.StartAsync().GetAwaiter().GetResult();
        BaseAddress = KestrelHostEnvironment.ResolveBaseAddress(_app);
    }

    public IServiceProvider Services => _app.Services;

    public string BaseAddress { get; }

    public void Dispose()
    {
        _app.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _environment.Dispose();
    }
}
