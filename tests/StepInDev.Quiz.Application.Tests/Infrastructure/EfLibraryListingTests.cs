using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Domain.Typing;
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

    [Test]
    public async Task TypingListLibrary_ReturnsMetadataModeAndLastAttemptOnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = await CreateDbAsync(connection);

        var time = new StubTimeProvider(Start);
        var control = TypingText.Create("Контроль", TypingLanguage.Ru, "Привет мир, тест.", null, time, "TYP234");
        control.Update("Контроль", TypingLanguage.Ru, "Привет мир, тест.", Start.AddHours(1), TypingMode.Control);
        var practice = TypingText.Create("Практика", TypingLanguage.Ru, "Обычный текст.", null, time, "TYP456");
        db.TypingTexts.AddRange(control, practice);

        var run = TypingRun.Create(control.Id, "8А", Start);
        db.TypingRuns.Add(run);

        var submitted = TypingAttempt.Open(control.Id, "Анна", Start.AddDays(1), totalChars: 17);
        submitted.AssignRun(run.Id);
        submitted.Submit(new TypingAttemptSubmissionData(
            ElapsedMs: 10_000,
            TotalKeystrokes: 17,
            CorrectKeystrokes: 17,
            ErrorCount: 0,
            WeakChars: null,
            Timestamp: Start.AddDays(3)));
        var laterOpenedOnly = TypingAttempt.Open(control.Id, "Борис", Start.AddDays(2), totalChars: 17);
        laterOpenedOnly.AssignRun(run.Id);
        db.TypingAttempts.AddRange(submitted, laterOpenedOnly);
        await db.SaveChangesAsync();

        var library = await new EfTypingTextRepository(db).ListLibrary();

        var controlEntry = library.Single(entry => entry.Id == control.Id);
        Assert.Multiple(() =>
        {
            Assert.That(controlEntry.Title, Is.EqualTo("Контроль"));
            Assert.That(controlEntry.Code, Is.EqualTo("TYP234"));
            Assert.That(controlEntry.Language, Is.EqualTo(TypingLanguage.Ru));
            Assert.That(controlEntry.CreatedAt, Is.EqualTo(Start));
            Assert.That(controlEntry.UpdatedAt, Is.EqualTo(Start.AddHours(1)));
            Assert.That(controlEntry.Mode, Is.EqualTo(TypingMode.Control));
            Assert.That(controlEntry.IsReady, Is.True);
            Assert.That(controlEntry.CharCount, Is.EqualTo(17));
            Assert.That(controlEntry.WordCount, Is.EqualTo(3));
            Assert.That(controlEntry.LastAttemptAt, Is.EqualTo(Start.AddDays(3)), "SubmittedAt wins over a later OpenedAt.");
        });

        var practiceEntry = library.Single(entry => entry.Id == practice.Id);
        Assert.Multiple(() =>
        {
            Assert.That(practiceEntry.Mode, Is.EqualTo(TypingMode.Practice));
            Assert.That(practiceEntry.LastAttemptAt, Is.Null);
        });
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
