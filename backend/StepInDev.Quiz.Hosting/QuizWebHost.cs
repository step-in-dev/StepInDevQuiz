using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Hosting.Filters;
using StepInDev.Quiz.Infrastructure.Llm;
using StepInDev.Quiz.Infrastructure.Persistence;
using StepInDev.Quiz.Infrastructure.Repositories;
using StepInDev.Quiz.Infrastructure.Settings;

namespace StepInDev.Quiz.Hosting;

public static class QuizWebHost
{
    public const int DesktopListenPort = 5080;

    public static WebApplication Create(string[] args, QuizHostKind kind)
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
#pragma warning disable S5332 // Desktop LAN hosting for students on the local network.
            builder.WebHost.UseUrls($"http://0.0.0.0:{DesktopListenPort}");
#pragma warning restore S5332
        }

        AddQuizServices(builder, kind);

        var app = builder.Build();
        ConfigurePipeline(app, kind);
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

        builder.Services.AddOpenApi();

        var (provider, connectionString) = ResolveDatabase(builder, kind);
        builder.Services.AddQuizDbContext(provider, connectionString);
        builder.Services.AddSingleton(TimeProvider.System);
        var settings = new FileAppSettingsStore(Path.Combine(GetQuizDataDirectory(), "settings.json"));
        builder.Services.AddSingleton<ILlmSettingsStore>(settings);
        builder.Services.AddSingleton<IGenerationPreferencesStore>(settings);
        builder.Services.AddSingleton<IUiPreferencesStore>(settings);
        builder.Services.AddSingleton<ILlmRequestLog>(_ =>
            new FileLlmRequestLog(Path.Combine(GetQuizDataDirectory(), "llm-requests.log")));
        builder.Services.AddSingleton<ILlmChatClient, OpenAiCompatibleChatClient>();
        builder.Services.AddScoped<IQuizRepository, EfQuizRepository>();
        builder.Services.AddScoped<IQuizDraftService, QuizDraftService>();
        builder.Services.AddScoped<IQuizFolderService, QuizFolderService>();
        builder.Services.AddScoped<IQuizPackageService, QuizPackageService>();
        builder.Services.AddScoped<IQuizTakingService, QuizTakingService>();
        builder.Services.AddScoped<IQuizGenerationService, QuizGenerationService>();
    }

    private static void ConfigurePipeline(WebApplication app, QuizHostKind kind)
    {
        if (kind == QuizHostKind.Cloud)
        {
            app.UseHttpsRedirection();
        }

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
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
    }

    private static (QuizDatabaseProvider Provider, string ConnectionString) ResolveDatabase(
        WebApplicationBuilder builder,
        QuizHostKind kind)
    {
        if (kind == QuizHostKind.Desktop)
        {
            var directory = GetQuizDataDirectory();
            return (QuizDatabaseProvider.Sqlite, $"Data Source={Path.Combine(directory, "quiz.db")}");
        }

        var connectionString = builder.Configuration.GetConnectionString("Quiz")
            ?? throw new InvalidOperationException("Не задана строка подключения «Quiz».");

        return builder.Environment.IsDevelopment()
            ? (QuizDatabaseProvider.Sqlite, connectionString)
            : (QuizDatabaseProvider.Postgres, connectionString);
    }

    private static string GetQuizDataDirectory()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "StepInDev",
            "Quiz");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
