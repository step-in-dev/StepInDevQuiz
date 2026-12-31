using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Hosting.Endpoints;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Hosting;

public static class QuizWebHost
{
    public static WebApplication Create(
        string[] args,
        Action<WebApplicationBuilder>? configureBuilder = null,
        int? listenPort = null)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory
        });

        var port = listenPort is >= UiPreferences.MinPort and <= UiPreferences.MaxPort
            ? listenPort.Value
            : UiPreferences.DefaultPort;
#pragma warning disable S5332 // Desktop LAN hosting for students on the local network.
        builder.WebHost.UseUrls($"http://*:{port}");
#pragma warning restore S5332

        ConfigureServices(builder);
        builder.Services.AddDesktopQuizCoreServices();
        configureBuilder?.Invoke(builder);

        return Build(builder);
    }

    public static WebApplication CreateForTests(
        string sqliteConnectionString,
        string contentRootPath,
        Action<WebApplicationBuilder>? configureBuilder = null,
        bool migrateDatabase = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sqliteConnectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRootPath);

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
            ContentRootPath = contentRootPath
        });

        ConfigureServices(builder);
        builder.Services.AddSqliteQuizDbContext(sqliteConnectionString);
        builder.Services.AddQuizCoreServices();
        configureBuilder?.Invoke(builder);

        return Build(builder, migrateDatabase);
    }

    public static IReadOnlyCollection<string> GetListenAddresses(WebApplication app)
    {
        var addresses = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()
            ?.Addresses;

        return addresses is null ? [] : [.. addresses];
    }

    private static void ConfigureServices(WebApplicationBuilder builder)
    {
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, HostingJsonSerializerContext.Default));
        builder.Services.AddHostedResponseCompression();
        builder.Services.AddHostedService<ImagePurgeHostedService>();
        builder.Services.AddSingleton<ReverseDnsLookup>(ClientHostNameResolver.DefaultLookupAsync);
        builder.Services.AddSingleton<ClientHostNameResolver>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<ClientHostNameResolver>());
    }

    private static WebApplication Build(WebApplicationBuilder builder, bool migrateDatabase = true)
    {
        var app = builder.Build();
        ConfigurePipeline(app);
        if (migrateDatabase)
        {
            MigrateDatabase(app);
        }

        return app;
    }

    private static void ConfigurePipeline(WebApplication app)
    {
        app.UseHostedStaticAssetsAndCompression();
        app.MapQuizEndpoints();
    }

    private static void MigrateDatabase(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizDbContext>();
        QuizDatabase.Migrate(db);
    }

    private sealed class ImagePurgeHostedService(IServiceScopeFactory scopeFactory) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            using var scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IQuizImageService>()
                .PurgeUnreferenced(cancellationToken)
                .ConfigureAwait(false);
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
