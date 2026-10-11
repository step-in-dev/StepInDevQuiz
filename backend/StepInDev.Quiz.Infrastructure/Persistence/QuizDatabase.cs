using Microsoft.EntityFrameworkCore;

namespace StepInDev.Quiz.Infrastructure.Persistence;

public static class QuizDatabase
{
    public static void Migrate(QuizDbContext db)
    {
        db.Database.Migrate();

        if (db.Database.IsSqlite())
        {
            db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
            db.Database.ExecuteSqlRaw("PRAGMA busy_timeout=5000;");
        }
    }
}
