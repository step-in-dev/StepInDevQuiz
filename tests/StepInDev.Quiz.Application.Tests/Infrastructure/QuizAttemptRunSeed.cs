using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

/// <summary>
/// Seeds a run for attempts inserted directly on a context in EF tests:
/// every persisted attempt must belong to a <see cref="QuizRun"/>.
/// </summary>
internal static class QuizAttemptRunSeed
{
    public static QuizAttempt WithEnsuredRun(this QuizAttempt attempt, SqliteQuizDbContext db)
    {
        var active = db.QuizRuns.Local.FirstOrDefault(run => run.QuizId == attempt.QuizId && run.IsActive)
            ?? db.QuizRuns.AsNoTracking().FirstOrDefault(run => run.QuizId == attempt.QuizId && run.IsActive);
        if (active is null)
        {
            active = QuizRun.Create(attempt.QuizId, null, attempt.OpenedAt);
            db.QuizRuns.Add(active);
        }

        attempt.AssignRun(active.Id);
        return attempt;
    }
}
