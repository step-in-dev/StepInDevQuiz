using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StepInDev.Quiz.Infrastructure.Persistence.PostgreSql;

public sealed class PostgresQuizDbContextFactory : IDesignTimeDbContextFactory<PostgresQuizDbContext>
{
    public PostgresQuizDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PostgresQuizDbContext>()
#pragma warning disable S2068 // Design-time local default for EF migrations only.
            .UseNpgsql("Host=localhost;Database=stepindev_quiz;Username=postgres;Password=postgres")
#pragma warning restore S2068
            .Options;

        return new PostgresQuizDbContext(options);
    }
}
