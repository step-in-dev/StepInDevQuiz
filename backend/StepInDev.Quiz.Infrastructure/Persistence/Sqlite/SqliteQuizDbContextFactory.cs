using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StepInDev.Quiz.Infrastructure.Persistence.Sqlite;

public sealed class SqliteQuizDbContextFactory : IDesignTimeDbContextFactory<SqliteQuizDbContext>
{
    public SqliteQuizDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite("Data Source=quiz.design.db")
            .Options;

        return new SqliteQuizDbContext(options);
    }
}
