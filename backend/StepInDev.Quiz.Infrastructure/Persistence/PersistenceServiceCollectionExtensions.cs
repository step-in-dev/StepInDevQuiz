using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddSqliteQuizDbContext(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        return services.AddDbContext<QuizDbContext, SqliteQuizDbContext>(options =>
            options.UseSqlite(connectionString));
    }
}
