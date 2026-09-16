using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StepInDev.Quiz.Infrastructure.Persistence.PostgreSql;

public sealed class PostgresQuizDbContextFactory : IDesignTimeDbContextFactory<PostgresQuizDbContext>
{
    public PostgresQuizDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PostgresQuizDbContext>()
            .UseNpgsql("Host=localhost;Database=stepindev_quiz;Username=postgres;Password=postgres")
            .Options;

        return new PostgresQuizDbContext(options);
    }
}
