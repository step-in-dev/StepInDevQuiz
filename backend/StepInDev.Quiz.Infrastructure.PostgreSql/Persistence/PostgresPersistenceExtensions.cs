using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StepInDev.Quiz.Infrastructure.Persistence.PostgreSql;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public static class PostgresPersistenceExtensions
{
    public static IServiceCollection AddPostgresQuizDbContext(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        return services.AddDbContext<QuizDbContext, PostgresQuizDbContext>(options =>
            options.UseNpgsql(connectionString));
    }
}
