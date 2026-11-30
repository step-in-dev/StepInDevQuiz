using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StepInDev.Quiz.Hosting.Endpoints;
using StepInDev.Quiz.Infrastructure.Persistence;

namespace StepInDev.Quiz.Hosting;

public static class ReviewWebHost
{
    public static WebApplication Create(
        string[] args,
        string accessToken,
        Action<WebApplicationBuilder>? configureBuilder = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory
        });

        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        ConfigureServices(builder, accessToken);
        builder.Services.AddDesktopQuizCoreServices();
        configureBuilder?.Invoke(builder);

        return Build(builder, migrateDatabase: false);
    }

    public static WebApplication CreateForTests(
        string sqliteConnectionString,
        string contentRootPath,
        string accessToken,
        Action<WebApplicationBuilder>? configureBuilder = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sqliteConnectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRootPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
            ContentRootPath = contentRootPath
        });

        ConfigureServices(builder, accessToken);
        builder.Services.AddSqliteQuizDbContext(sqliteConnectionString);
        builder.Services.AddQuizCoreServices();
        configureBuilder?.Invoke(builder);

        return Build(builder, migrateDatabase: true);
    }

    private static void ConfigureServices(WebApplicationBuilder builder, string accessToken)
    {
        builder.Services.AddSingleton(new ReviewAccessToken(accessToken));
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, HostingJsonSerializerContext.Default));
    }

    private static WebApplication Build(WebApplicationBuilder builder, bool migrateDatabase)
    {
        var app = builder.Build();
        var wwwroot = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
        if (Directory.Exists(wwwroot))
        {
            app.UseDefaultFiles();
            app.UseStaticFiles();
        }

        app.MapReviewEndpoints();
        if (migrateDatabase)
        {
            using var scope = app.Services.CreateScope();
            QuizDatabase.Migrate(scope.ServiceProvider.GetRequiredService<QuizDbContext>());
        }

        return app;
    }
}
