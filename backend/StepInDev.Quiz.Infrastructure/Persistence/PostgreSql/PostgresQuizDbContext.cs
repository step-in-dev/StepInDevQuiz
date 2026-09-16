using Microsoft.EntityFrameworkCore;

namespace StepInDev.Quiz.Infrastructure.Persistence.PostgreSql;

public sealed class PostgresQuizDbContext : QuizDbContext
{
    public PostgresQuizDbContext(DbContextOptions<PostgresQuizDbContext> options)
        : base(options)
    {
    }
}
