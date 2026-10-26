using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Hosting.Filters;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Hosting;

public static class QuizWebHost
{
    public static WebApplication Create(
        string[] args,
        QuizHostKind kind,
        Action<WebApplicationBuilder>? configureBuilder = null,
        Action<WebApplication>? configureApp = null,
        int? listenPort = null)
    {
        var builder = kind == QuizHostKind.Desktop
            ? WebApplication.CreateBuilder(new WebApplicationOptions
            {
                Args = args,
                ContentRootPath = AppContext.BaseDirectory
            })
            : WebApplication.CreateBuilder(args);

        if (kind == QuizHostKind.Desktop)
        {
            var port = listenPort is >= UiPreferences.MinPort and <= UiPreferences.MaxPort
                ? listenPort.Value
                : UiPreferences.DefaultPort;
#pragma warning disable S5332 // Desktop LAN hosting for students on the local network.
            builder.WebHost.UseUrls($"http://*:{port}");
#pragma warning restore S5332
        }

        AddQuizServices(builder, kind);
        configureBuilder?.Invoke(builder);

        var app = builder.Build();
        ConfigurePipeline(app, kind);
        configureApp?.Invoke(app);
        MigrateDatabase(app);
        return app;
    }

    public static void Run(string[] args, QuizHostKind kind) => Create(args, kind).Run();

    public static IReadOnlyCollection<string> GetListenAddresses(WebApplication app)
    {
        var addresses = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()
            ?.Addresses;

        return addresses is null ? [] : [.. addresses];
    }

    private static void AddQuizServices(WebApplicationBuilder builder, QuizHostKind kind)
    {
        builder.Services.AddControllers(options => options.Filters.Add<QuizExceptionFilter>())
            .AddApplicationPart(typeof(QuizWebHost).Assembly);

        if (kind == QuizHostKind.Desktop)
        {
            builder.Services.AddDesktopQuizCoreServices();
        }
        else
        {
            builder.Services.AddQuizCoreServices();
        }
    }

    private static void ConfigurePipeline(WebApplication app, QuizHostKind kind)
    {
        if (kind == QuizHostKind.Cloud)
        {
            app.UseHttpsRedirection();
        }

        var wwwroot = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
        if (Directory.Exists(wwwroot))
        {
            // Serve the TypeScript player (and later the teacher editor) as static files.
            app.UseDefaultFiles();
            app.UseStaticFiles();
        }

        app.UseAuthorization();
        app.MapControllers();
    }

    private static void MigrateDatabase(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizDbContext>();
        QuizDatabase.Migrate(db);
        scope.ServiceProvider.GetRequiredService<IQuizImageService>()
            .PurgeUnreferenced()
            .GetAwaiter()
            .GetResult();
    }
}
