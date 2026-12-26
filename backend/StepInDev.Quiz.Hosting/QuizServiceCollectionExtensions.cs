using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Infrastructure.Llm;
using StepInDev.Quiz.Infrastructure.Persistence;
using StepInDev.Quiz.Infrastructure.Repositories;
using StepInDev.Quiz.Infrastructure.Settings;

namespace StepInDev.Quiz.Hosting;

public static class QuizServiceCollectionExtensions
{
    public const string LlmRequestLogEnvVar = "STEPINDEV_LLM_LOG";

    public static IServiceCollection AddQuizCoreServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton(TimeProvider.System);
        var settings = new FileAppSettingsStore(QuizPaths.GetSettingsPath());
        services.AddSingleton<ILlmSettingsStore>(settings);
        services.AddSingleton<IGenerationPreferencesStore>(settings);
        services.AddSingleton<IUiPreferencesStore>(settings);
        services.AddSingleton<INewQuizDefaultsStore>(settings);
        services.AddSingleton<ILlmRequestLog>(_ => CreateLlmRequestLog());
        services.AddSingleton<ILlmChatClient, OpenAiCompatibleChatClient>();
        services.AddScoped<IQuizRepository, EfQuizRepository>();
        services.AddScoped<ICrosswordRepository, EfCrosswordRepository>();
        services.AddScoped<IQuizAttemptRepository, EfQuizAttemptRepository>();
        services.AddScoped<IQuizRunRepository, EfQuizRunRepository>();
        services.AddScoped<IQuizImageRepository, EfQuizImageRepository>();
        services.AddScoped<IMarkScaleRepository, EfMarkScaleRepository>();
        services.AddScoped<IQuizService, QuizService>();
        services.AddScoped<IQuizFolderService, QuizFolderService>();
        services.AddScoped<IJoinCodeRepository, EfJoinCodeRepository>();
        services.AddScoped<IJoinCodeService, JoinCodeService>();
        services.AddScoped<ICrosswordService, CrosswordService>();
        services.AddScoped<ICrosswordFolderService, CrosswordFolderService>();
        services.AddScoped<ICrosswordPackageService, CrosswordPackageService>();
        services.AddScoped<ICrosswordTakingService, CrosswordTakingService>();
        services.AddSingleton<IBuiltInCrosswords, BuiltInCrosswords>();
        services.AddSingleton<IBuiltInTypingTexts, BuiltInTypingTexts>();
        services.AddScoped<ITypingTextRepository, EfTypingTextRepository>();
        services.AddScoped<ITypingAttemptRepository, EfTypingAttemptRepository>();
        services.AddScoped<ITypingRunRepository, EfTypingRunRepository>();
        services.AddScoped<ITypingTextService, TypingTextService>();
        services.AddScoped<ITypingFolderService, TypingFolderService>();
        services.AddScoped<ITypingCatalogService, TypingCatalogService>();
        services.AddScoped<ITypingTakingService, TypingTakingService>();
        services.AddScoped<ITypingAttemptService, TypingAttemptService>();
        services.AddScoped<ITypingRunService, TypingRunService>();
        services.AddScoped<IMarkScaleService, MarkScaleService>();
        services.AddScoped<IQuizPackageService, QuizPackageService>();
        services.AddScoped<IQuizDocxExportService, QuizDocxExportService>();
        services.AddScoped<IQuizImageService, QuizImageService>();
        services.AddScoped<QuizAttemptService>();
        services.AddScoped<IQuizAttemptService>(sp => sp.GetRequiredService<QuizAttemptService>());
        services.AddScoped<IQuizRunService, QuizRunService>();
        services.AddScoped<IQuizTakingService, QuizTakingService>();
        services.AddScoped<IQuizAnalyticsService, QuizAnalyticsService>();
        services.AddScoped<IQuizGenerationService, QuizGenerationService>();
        services.AddScoped<IQuizVariantService, QuizVariantService>();
        services.AddScoped<ICrosswordLlmService, CrosswordLlmService>();
        return services;
    }

    public static IServiceCollection AddDesktopQuizCoreServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSqliteQuizDbContext(QuizPaths.GetDesktopSqliteConnectionString());
        return services.AddQuizCoreServices();
    }

    public static bool IsLlmRequestLogEnabled(string? value)
    {
        var trimmed = value?.Trim();
        return string.Equals(trimmed, "1", StringComparison.Ordinal)
            || string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase);
    }

    private static ILlmRequestLog CreateLlmRequestLog() =>
        IsLlmRequestLogEnabled(Environment.GetEnvironmentVariable(LlmRequestLogEnvVar))
            ? new FileLlmRequestLog(QuizPaths.GetLlmRequestLogPath())
            : NullLlmRequestLog.Instance;
}
