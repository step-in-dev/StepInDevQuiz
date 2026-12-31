using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using StepInDev.Quiz.Hosting;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

public sealed class KestrelReviewHostFactory : IDisposable
{
    public const string AccessToken = "review-e2e-token";

    private readonly KestrelHostEnvironment _environment;
    private readonly WebApplication _app;

    public KestrelReviewHostFactory()
    {
        _environment = new KestrelHostEnvironment("quiz-review-e2e");
        _app = ReviewWebHost.CreateForTests(
            $"Data Source={_environment.DbPath}",
            _environment.ContentRoot,
            AccessToken,
            builder =>
            {
                builder.Logging.SetMinimumLevel(LogLevel.Warning);
                builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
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
