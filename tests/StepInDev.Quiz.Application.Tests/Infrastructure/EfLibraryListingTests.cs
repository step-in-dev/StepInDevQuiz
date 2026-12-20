using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfLibraryListingTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 10, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task QuizListLibrary_ReturnsMetadataAndLastAttemptOnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = await CreateDbAsync(connection);

        var time = new StubTimeProvider(Start);
        var taken = QuizAggregate.Create(time, code: "K7M2P4");
        taken.ReplaceContent(
            "Дроби",
            [
                Question.Create(Guid.NewGuid(), "Первый", QuestionType.SingleChoice, string.Empty, []),
                Question.Create(Guid.NewGuid(), "Второй", QuestionType.SingleChoice, string.Empty, [])
            ],
            Start.AddHours(1));
        var practice = QuizAggregate.Create(time, mode: QuizMode.Practice, code: "PR4CT9");
        db.Quizzes.AddRange(taken, practice);
        await db.SaveChangesAsync();

        var submitted = QuizAttempt.Open(taken.Id, "Анна", Start.AddDays(1));
        submitted.Submit(new QuizAttemptProgress(1, 2, "{}", "{}", "{}", Start.AddDays(3)));
        var laterOpenedOnly = QuizAttempt.Open(taken.Id, "Борис", Start.AddDays(2));
        db.QuizAttempts.AddRange(submitted.WithEnsuredRun(db), laterOpenedOnly.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var library = await new EfQuizRepository(db).ListLibrary();

        var takenEntry = library.Single(entry => entry.Id == taken.Id);
        Assert.That(takenEntry.Title, Is.EqualTo("Дроби"));
        Assert.That(takenEntry.Code, Is.EqualTo("K7M2P4"));
        Assert.That(takenEntry.CreatedAt, Is.EqualTo(Start));
        Assert.That(takenEntry.UpdatedAt, Is.EqualTo(Start.AddHours(1)));
        Assert.That(takenEntry.Mode, Is.EqualTo(QuizMode.Control));
        Assert.That(takenEntry.LastAttemptAt, Is.EqualTo(Start.AddDays(3)), "SubmittedAt wins over a later OpenedAt.");

        var practiceEntry = library.Single(entry => entry.Id == practice.Id);
        Assert.That(practiceEntry.Mode, Is.EqualTo(QuizMode.Practice));
        Assert.That(practiceEntry.LastAttemptAt, Is.Null);
    }

    [Test]
    public async Task QuizListLibrary_DoesNotQueryQuestionsOrChoices()
    {
        var interceptor = new CommandTextCaptureInterceptor();
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = await CreateDbAsync(connection, interceptor);

        var time = new StubTimeProvider(Start);
        var quiz = QuizAggregate.Create(time, code: "RDY234");
        quiz.ReplaceContent(
            "Готовый",
            [
                Question.Create(
                    Guid.NewGuid(),
                    "Столица?",
                    QuestionType.SingleChoice,
                    string.Empty,
                    [
                        Choice.Create(Guid.NewGuid(), "Минск", true),
                        Choice.Create(Guid.NewGuid(), "Брест", false)
                    ])
            ],
            Start.AddHours(1));
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        interceptor.Commands.Clear();
        var entry = (await new EfQuizRepository(db).ListLibrary()).Single();

        Assert.That(entry.Title, Is.EqualTo("Готовый"));
        Assert.That(interceptor.Commands, Is.Not.Empty);
        Assert.That(
            interceptor.Commands,
            Has.None.Matches<string>(sql =>
                sql.Contains("Questions", StringComparison.OrdinalIgnoreCase)
                || sql.Contains("Choices", StringComparison.OrdinalIgnoreCase)));
    }

    [Test]
    public async Task CrosswordListLibrary_ReturnsCreatedAtAndCodeOnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = await CreateDbAsync(connection);

        var crossword = Crossword.Create("Кот", null, SampleLayouts.CatAndCurrent(), new StubTimeProvider(Start), "CRS234");
        db.Crosswords.Add(crossword);
        await db.SaveChangesAsync();

        var entry = (await new EfCrosswordRepository(db).ListLibrary()).Single();

        Assert.That(entry.CreatedAt, Is.EqualTo(Start));
        Assert.That(entry.Code, Is.EqualTo("CRS234"));
    }

    private static async Task<SqliteQuizDbContext> CreateDbAsync(
        SqliteConnection connection,
        DbCommandInterceptor? interceptor = null)
    {
        var builder = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection);
        if (interceptor is not null)
        {
            builder.AddInterceptors(interceptor);
        }

        var db = new SqliteQuizDbContext(builder.Options);
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    private sealed class CommandTextCaptureInterceptor : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
        {
            Commands.Add(command.CommandText);
            return result;
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return new ValueTask<InterceptionResult<DbDataReader>>(result);
        }
    }
}
