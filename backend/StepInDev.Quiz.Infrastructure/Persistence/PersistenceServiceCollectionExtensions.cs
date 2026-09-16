using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Infrastructure.Persistence.PostgreSql;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddQuizDbContext(
        this IServiceCollection services,
        QuizDatabaseProvider provider,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        return provider switch
        {
            QuizDatabaseProvider.Sqlite => services.AddDbContext<QuizDbContext, SqliteQuizDbContext>(options =>
                options.UseSqlite(connectionString)),
            QuizDatabaseProvider.Postgres => services.AddDbContext<QuizDbContext, PostgresQuizDbContext>(options =>
                options.UseNpgsql(connectionString)),
            _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Unknown database provider.")
        };
    }
}
