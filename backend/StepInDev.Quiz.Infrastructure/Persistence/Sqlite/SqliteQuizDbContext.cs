using Microsoft.EntityFrameworkCore;

namespace StepInDev.Quiz.Infrastructure.Persistence.Sqlite;

public sealed class SqliteQuizDbContext : QuizDbContext
{
    public SqliteQuizDbContext(DbContextOptions<SqliteQuizDbContext> options)
        : base(options)
    {
    }
}
