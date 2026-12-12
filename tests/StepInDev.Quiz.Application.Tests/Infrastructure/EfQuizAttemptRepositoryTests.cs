using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class EfQuizAttemptRepositoryTests
{
    [Test]
    public async Task ListByQuizId_OrdersNewestFirstOnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var older = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow);
        db.QuizAttempts.Add(older.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        time.UtcNow = time.UtcNow.AddMinutes(5);
        var newer = QuizAttempt.Open(quiz.Id, "Bob", time.UtcNow);
        db.QuizAttempts.Add(newer.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        var list = await repository.ListByQuizId(quiz.Id);

        Assert.That(list[0].FullName, Is.EqualTo("Bob"));
        Assert.That(list[1].FullName, Is.EqualTo("Ann"));
        Assert.That(list, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task ListByQuizId_ReturnsListRowsWithoutRequiringJsonBlobs()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var attempt = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow);
        attempt.Submit(new QuizAttemptProgress(
            Correct: 1,
            Total: 1,
            AnswersJson: """{"answers":[]}""",
            GradeJson: """{"correct":1,"total":1,"questions":[]}""",
            QuizSnapshotJson: """{"id":"00000000-0000-0000-0000-000000000001","title":"T","code":"AAAA2B","questions":[]}""",
            Timestamp: time.UtcNow.AddMinutes(1)));
        db.QuizAttempts.Add(attempt.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        var list = await repository.ListByQuizId(quiz.Id);

        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].FullName, Is.EqualTo("Ann"));
        Assert.That(list[0].Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(list[0].Correct, Is.EqualTo(1));
        Assert.That(list[0].ProgressUpdatedAt, Is.EqualTo(time.UtcNow.AddMinutes(1)));

        var loaded = await repository.GetById(attempt.Id);
        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded!.AnswersJson, Does.Contain("answers"));
        Assert.That(loaded.QuizSnapshotJson, Does.Contain("AAAA2B"));
    }

    [Test]
    public async Task ListSubmittedDetailsByQuizId_ReturnsOnlySubmittedJsonRows()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var opened = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow);
        db.QuizAttempts.Add(opened.WithEnsuredRun(db));
        var submitted = QuizAttempt.Open(quiz.Id, "Bob", time.UtcNow.AddMinutes(1));
        submitted.Submit(new QuizAttemptProgress(
            Correct: 1,
            Total: 1,
            AnswersJson: """{"answers":[]}""",
            GradeJson: """{"correct":1,"total":1,"questions":[]}""",
            QuizSnapshotJson: """{"id":"00000000-0000-0000-0000-000000000001","title":"T","code":"AAAA2B","questions":[]}""",
            Timestamp: time.UtcNow.AddMinutes(2)));
        db.QuizAttempts.Add(submitted.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        var list = await repository.ListSubmittedDetailsByQuizId(quiz.Id);

        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].Id, Is.EqualTo(submitted.Id));
        Assert.That(list[0].AnswersJson, Does.Contain("answers"));
        Assert.That(list[0].GradeJson, Does.Contain("correct"));
        Assert.That(list[0].QuizSnapshotJson, Does.Contain("AAAA2B"));
        Assert.That(list[0].SubmittedAt, Is.EqualTo(time.UtcNow.AddMinutes(2)));
    }

    [Test]
    public async Task DeleteById_RemovesOnlyThatAttempt()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var keep = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow);
        var remove = QuizAttempt.Open(quiz.Id, "Bob", time.UtcNow.AddMinutes(1));
        db.QuizAttempts.AddRange(keep.WithEnsuredRun(db), remove.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        Assert.That(await repository.DeleteById(remove.Id), Is.True);
        Assert.That(await repository.DeleteById(remove.Id), Is.False);

        var list = await repository.ListByQuizId(quiz.Id);
        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].FullName, Is.EqualTo("Ann"));
    }

    [Test]
    public async Task Add_DuplicateId_ThrowsAttemptConflict()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var setup = new SqliteQuizDbContext(options);
        await setup.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        setup.Quizzes.Add(quiz);
        await setup.SaveChangesAsync();

        var attemptId = Guid.NewGuid();
        var snapshotJson =
            """{"id":"00000000-0000-0000-0000-000000000001","title":"T","code":"AAAA2B","questions":[]}""";

        await using (var winnerDb = new SqliteQuizDbContext(options))
        {
            var winner = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow, attemptId);
            winner.Submit(new QuizAttemptProgress(
                Correct: 1,
                Total: 1,
                AnswersJson: """{"answers":[]}""",
                GradeJson: """{"correct":1,"total":1,"questions":[]}""",
                QuizSnapshotJson: snapshotJson,
                Timestamp: time.UtcNow.AddMinutes(1)));
            await new EfQuizAttemptRepository(winnerDb).Add(winner.WithEnsuredRun(winnerDb));
        }

        // Separate context = concurrent request that lost the race after GetById saw null.
        await using var loserDb = new SqliteQuizDbContext(options);
        var duplicate = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow, attemptId);
        duplicate.Submit(new QuizAttemptProgress(
            Correct: 1,
            Total: 1,
            AnswersJson: """{"answers":[]}""",
            GradeJson: """{"correct":1,"total":1,"questions":[]}""",
            QuizSnapshotJson: snapshotJson,
            Timestamp: time.UtcNow.AddMinutes(1)));

        var ex = Assert.ThrowsAsync<QuizAttemptConflictException>(() =>
            new EfQuizAttemptRepository(loserDb).Add(duplicate.WithEnsuredRun(loserDb)));
        Assert.That(ex!.InnerException, Is.InstanceOf<DbUpdateException>());
    }

    [Test]
    public async Task DeleteByQuizId_RemovesAllAttemptsForQuiz()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quizA = QuizAggregate.Create(time);
        var quizB = QuizAggregate.Create(time);
        db.Quizzes.AddRange(quizA, quizB);
        await db.SaveChangesAsync();

        db.QuizAttempts.AddRange(
            QuizAttempt.Open(quizA.Id, "Ann", time.UtcNow).WithEnsuredRun(db),
            QuizAttempt.Open(quizA.Id, "Bob", time.UtcNow.AddMinutes(1)).WithEnsuredRun(db),
            QuizAttempt.Open(quizB.Id, "Cara", time.UtcNow.AddMinutes(2)).WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        Assert.That(await repository.DeleteByQuizId(quizA.Id), Is.EqualTo(2));
        Assert.That(await repository.ListByQuizId(quizA.Id), Is.Empty);
        Assert.That(await repository.ListByQuizId(quizB.Id), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task DeleteById_DetachesTrackedAttempt()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>().UseSqlite(connection).Options;
        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();
        var ann = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow).WithEnsuredRun(db);
        db.QuizAttempts.Add(ann);
        await db.SaveChangesAsync();

        // Track only the attempt, as a long-lived context that loaded it earlier would.
        db.ChangeTracker.Clear();
        var tracked = await db.QuizAttempts.SingleAsync(item => item.Id == ann.Id);
        Assert.That(db.ChangeTracker.Entries<QuizRun>(), Is.Empty);

        Assert.That(await new EfQuizAttemptRepository(db).DeleteById(ann.Id), Is.True);
        Assert.That(
            db.ChangeTracker.Entries<QuizAttempt>().Any(entry => entry.Entity.Id == tracked.Id),
            Is.False);
        Assert.That(await db.QuizAttempts.CountAsync(), Is.EqualTo(0));
    }

    [Test]
    public async Task DeleteByQuizId_DetachesTrackedAttemptsAndRuns()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>().UseSqlite(connection).Options;
        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();
        var ann = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow).WithEnsuredRun(db);
        db.QuizAttempts.Add(ann);
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        _ = await db.QuizAttempts.SingleAsync(item => item.Id == ann.Id);
        _ = await db.QuizRuns.SingleAsync(item => item.QuizId == quiz.Id);

        Assert.That(await new EfQuizAttemptRepository(db).DeleteByQuizId(quiz.Id), Is.EqualTo(1));
        Assert.That(
            db.ChangeTracker.Entries<QuizAttempt>().Any(entry => entry.Entity.Id == ann.Id),
            Is.False);
        Assert.That(
            db.ChangeTracker.Entries<QuizRun>().Any(entry => entry.Entity.QuizId == quiz.Id),
            Is.False);
        Assert.That(await db.QuizAttempts.CountAsync(), Is.EqualTo(0));
        Assert.That(await db.QuizRuns.CountAsync(), Is.EqualTo(0));
    }

    [Test]
    public async Task TryUpdateProgressIfOpened_WritesWhileOpened()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var attempt = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow);
        db.QuizAttempts.Add(attempt.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        var progressUpdatedAt = time.UtcNow.AddMinutes(1);
        var saved = await repository.TryUpdateProgressIfOpened(
            attempt.Id,
            new QuizAttemptProgress(
                Correct: 0,
                Total: 1,
                AnswersJson: ProgressAnswers,
                GradeJson: ProgressGrade,
                QuizSnapshotJson: SnapshotJson,
                Timestamp: progressUpdatedAt,
                FocusLossCount: 2,
                ClientIpAddress: "10.0.0.8"));

        Assert.That(saved, Is.True);
        var loaded = await repository.GetById(attempt.Id);
        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded!.Status, Is.EqualTo(QuizAttemptStatus.Opened));
        Assert.That(loaded.Correct, Is.EqualTo(0));
        Assert.That(loaded.Total, Is.EqualTo(1));
        Assert.That(loaded.FocusLossCount, Is.EqualTo(2));
        Assert.That(loaded.ClientIpAddress, Is.EqualTo("10.0.0.8"));
        Assert.That(loaded.AnswersJson, Is.EqualTo(ProgressAnswers));
        Assert.That(loaded.ProgressUpdatedAt, Is.EqualTo(progressUpdatedAt));
        Assert.That(loaded.SubmittedAt, Is.Null);

        var listed = await repository.ListByQuizId(quiz.Id);
        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.That(listed[0].ProgressUpdatedAt, Is.EqualTo(progressUpdatedAt));
        Assert.That(listed[0].Correct, Is.EqualTo(0));
        Assert.That(listed[0].ClientIpAddress, Is.EqualTo("10.0.0.8"));
    }

    [Test]
    public async Task TryUpdateProgressIfOpened_AfterSubmitOnAnotherContext_ReturnsFalse()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        Guid attemptId;
        await using (var setup = new SqliteQuizDbContext(options))
        {
            await setup.Database.EnsureCreatedAsync();
            var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
            var quiz = QuizAggregate.Create(time);
            setup.Quizzes.Add(quiz);
            await setup.SaveChangesAsync();

            var attempt = QuizAttempt.Open(quiz.Id, "Ann", time.UtcNow);
            setup.QuizAttempts.Add(attempt.WithEnsuredRun(setup));
            await setup.SaveChangesAsync();
            attemptId = attempt.Id;
        }

        await using (var submitDb = new SqliteQuizDbContext(options))
        {
            var submitRepo = new EfQuizAttemptRepository(submitDb);
            var loaded = await submitRepo.GetById(attemptId);
            Assert.That(loaded, Is.Not.Null);
            loaded!.Submit(new QuizAttemptProgress(
                Correct: 1,
                Total: 1,
                AnswersJson: SubmitAnswers,
                GradeJson: SubmitGrade,
                QuizSnapshotJson: SnapshotJson,
                Timestamp: DateTimeOffset.UtcNow));
            await submitRepo.SaveChanges();
        }

        await using var progressDb = new SqliteQuizDbContext(options);
        var progressRepo = new EfQuizAttemptRepository(progressDb);
        var saved = await progressRepo.TryUpdateProgressIfOpened(
            attemptId,
            new QuizAttemptProgress(
                Correct: 0,
                Total: 1,
                AnswersJson: ProgressAnswers,
                GradeJson: ProgressGrade,
                QuizSnapshotJson: SnapshotJson,
                Timestamp: DateTimeOffset.UtcNow,
                FocusLossCount: 9));

        Assert.That(saved, Is.False);
        var final = await progressRepo.GetById(attemptId);
        Assert.That(final, Is.Not.Null);
        Assert.That(final!.Status, Is.EqualTo(QuizAttemptStatus.Submitted));
        Assert.That(final.Correct, Is.EqualTo(1));
        Assert.That(final.AnswersJson, Is.EqualTo(SubmitAnswers));
        Assert.That(final.FocusLossCount, Is.Null);
    }

    [Test]
    public async Task ListAndTryUpdate_RoundTripQuestionProgress()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var attempt = QuizAttempt.Open(
            quiz.Id,
            "Ann",
            time.UtcNow,
            currentQuestion: 1,
            questionCount: 12);
        db.QuizAttempts.Add(attempt.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        var listedBefore = await repository.ListByQuizId(quiz.Id);
        Assert.That(listedBefore[0].CurrentQuestion, Is.EqualTo(1));
        Assert.That(listedBefore[0].QuestionCount, Is.EqualTo(12));

        var progressUpdatedAt = time.UtcNow.AddMinutes(1);
        var saved = await repository.TryUpdateProgressIfOpened(
            attempt.Id,
            new QuizAttemptProgress(
                Correct: 0,
                Total: 12,
                AnswersJson: ProgressAnswers,
                GradeJson: ProgressGrade,
                QuizSnapshotJson: SnapshotJson,
                Timestamp: progressUpdatedAt,
                FocusLossCount: 1,
                CurrentQuestion: 7,
                QuestionCount: 12));

        Assert.That(saved, Is.True);
        var loaded = await repository.GetById(attempt.Id);
        Assert.That(loaded!.CurrentQuestion, Is.EqualTo(7));
        Assert.That(loaded.QuestionCount, Is.EqualTo(12));

        var listed = await repository.ListByQuizId(quiz.Id);
        Assert.That(listed[0].CurrentQuestion, Is.EqualTo(7));
        Assert.That(listed[0].QuestionCount, Is.EqualTo(12));
    }

    [Test]
    public async Task TryUpdateProgressIfOpened_OmittingQuestionProgress_PreservesExisting()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var attempt = QuizAttempt.Open(
            quiz.Id,
            "Ann",
            time.UtcNow,
            currentQuestion: 7,
            questionCount: 12);
        db.QuizAttempts.Add(attempt.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        var saved = await repository.TryUpdateProgressIfOpened(
            attempt.Id,
            new QuizAttemptProgress(
                Correct: 1,
                Total: 12,
                AnswersJson: ProgressAnswers,
                GradeJson: ProgressGrade,
                QuizSnapshotJson: SnapshotJson,
                Timestamp: time.UtcNow.AddMinutes(1),
                FocusLossCount: 0));

        Assert.That(saved, Is.True);
        var loaded = await repository.GetById(attempt.Id);
        Assert.That(loaded!.CurrentQuestion, Is.EqualTo(7));
        Assert.That(loaded.QuestionCount, Is.EqualTo(12));
        Assert.That(loaded.Correct, Is.EqualTo(1));
    }

    [Test]
    public async Task TryUpdateProgressIfOpened_ShrinksQuestionCount_ClampsExistingCurrent()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new SqliteQuizDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var time = new StubTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero));
        var quiz = QuizAggregate.Create(time);
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var attempt = QuizAttempt.Open(
            quiz.Id,
            "Ann",
            time.UtcNow,
            currentQuestion: 12,
            questionCount: 12);
        db.QuizAttempts.Add(attempt.WithEnsuredRun(db));
        await db.SaveChangesAsync();

        var repository = new EfQuizAttemptRepository(db);
        var saved = await repository.TryUpdateProgressIfOpened(
            attempt.Id,
            new QuizAttemptProgress(
                Correct: 0,
                Total: 11,
                AnswersJson: ProgressAnswers,
                GradeJson: ProgressGrade,
                QuizSnapshotJson: SnapshotJson,
                Timestamp: time.UtcNow.AddMinutes(1),
                FocusLossCount: 0,
                QuestionCount: 11));

        Assert.That(saved, Is.True);
        var loaded = await repository.GetById(attempt.Id);
        Assert.That(loaded!.QuestionCount, Is.EqualTo(11));
        Assert.That(loaded.CurrentQuestion, Is.EqualTo(11));
    }

    private const string ProgressAnswers = """{"answers":[{"text":"Lyon"}]}""";
    private const string ProgressGrade = """{"correct":0,"total":1,"questions":[]}""";
    private const string SubmitAnswers = """{"answers":[{"text":"Paris"}]}""";
    private const string SubmitGrade = """{"correct":1,"total":1,"questions":[]}""";
    private const string SnapshotJson =
        """{"id":"00000000-0000-0000-0000-000000000001","title":"T","code":"AAAA2B","questions":[]}""";
}
