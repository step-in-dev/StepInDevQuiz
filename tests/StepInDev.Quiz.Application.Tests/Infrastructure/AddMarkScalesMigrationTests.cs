using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Infrastructure.Persistence.Sqlite;
using StepInDev.Quiz.Infrastructure.Repositories;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Infrastructure;

[TestFixture]
public sealed class AddMarkScalesMigrationTests
{
    private static readonly Guid StarterId = Guid.Parse("a1111111-1111-4111-8111-111111111111");

    [Test]
    public async Task MigratesEmptyDatabase_SeedsStarterScaleAsDefault()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT "Id", "Name", "NameNormalized", "IsDefaultForNewQuizzes", "BandsJson"
                FROM "MarkScales"
                """;
            await using var reader = await command.ExecuteReaderAsync();
            Assert.That(await reader.ReadAsync(), Is.True);
            Assert.That(Guid.Parse(reader.GetString(0)), Is.EqualTo(StarterId));
            Assert.That(reader.GetString(1), Is.EqualTo("Десятибалльная"));
            Assert.That(reader.GetString(2), Is.EqualTo("ДЕСЯТИБАЛЛЬНАЯ"));
            Assert.That(reader.GetBoolean(3), Is.True);
            Assert.That(reader.GetString(4), Does.Contain("\"label\":\"10\""));
            Assert.That(await reader.ReadAsync(), Is.False);
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT COUNT(*) FROM pragma_table_info('Quizzes') WHERE name = 'MarkScaleId'
                """;
            var count = Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
            Assert.That(count, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task DeletingStarter_DoesNotReseedOnRemigrate()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """DELETE FROM "MarkScales";""";
            await command.ExecuteNonQueryAsync();
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """SELECT COUNT(*) FROM "MarkScales";""";
            var count = Convert.ToInt64(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
            Assert.That(count, Is.EqualTo(0));
        }
    }

    [Test]
    public async Task DeletingScaleThroughEf_SetsQuizMarkScaleIdToNull()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;

        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Guid quizId;
        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
            var quiz = QuizAggregate.Create(time, markScaleId: StarterId);
            db.Quizzes.Add(quiz);
            await db.SaveChangesAsync();
            quizId = quiz.Id;
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var scale = await db.MarkScales.SingleAsync(item => item.Id == StarterId);
            db.MarkScales.Remove(scale);
            await db.SaveChangesAsync();
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var quiz = await db.Quizzes.SingleAsync(item => item.Id == quizId);
            Assert.That(quiz.MarkScaleId, Is.Null);
        }
    }

    [Test]
    public async Task NameNormalizedUniqueIndex_RejectsCaseVariant()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.MarkScales.RemoveRange(db.MarkScales);
            await db.SaveChangesAsync();
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var repository = new EfMarkScaleRepository(db);
            await repository.Add(MarkScale.Create(Guid.NewGuid(), "Scale", MarkScale.StarterBands, now));
            await repository.SaveChanges();

            await repository.Add(MarkScale.Create(Guid.NewGuid(), "scale", MarkScale.StarterBands, now));
            var ex = Assert.ThrowsAsync<InvalidQuizException>(() => repository.SaveChanges());
            Assert.That(ex!.Message, Is.EqualTo("Шкала «Scale» уже существует."));
        }
    }

    [Test]
    public async Task SaveLibrary_ThroughEf_SwapsNames()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.MarkScales.RemoveRange(db.MarkScales);
            await db.SaveChangesAsync();
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var repository = new EfMarkScaleRepository(db);
            var service = new MarkScaleService(repository, time);
            var firstId = Guid.NewGuid();
            var secondId = Guid.NewGuid();
            await service.SaveLibrary(
            [
                new MarkScaleContent(firstId, "Alpha", MarkScale.StarterBands),
                new MarkScaleContent(secondId, "Beta", MarkScale.StarterBands)
            ]);

            await service.SaveLibrary(
            [
                new MarkScaleContent(firstId, "Beta", MarkScale.StarterBands),
                new MarkScaleContent(secondId, "Alpha", MarkScale.StarterBands)
            ]);

            Assert.That((await repository.GetById(firstId))!.Name, Is.EqualTo("Beta"));
            Assert.That((await repository.GetById(secondId))!.Name, Is.EqualTo("Alpha"));
            Assert.That((await repository.GetById(firstId))!.NameNormalized, Is.EqualTo("BETA"));
            Assert.That((await repository.GetById(secondId))!.NameNormalized, Is.EqualTo("ALPHA"));
        }
    }

    [Test]
    public async Task SaveLibrary_RenamePhaseFailure_RollsBackTemporaryNames()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<SqliteQuizDbContext>()
            .UseSqlite(connection)
            .Options;
        var time = new StubTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();

        await using (var db = new SqliteQuizDbContext(options))
        {
            await db.Database.MigrateAsync();
            db.MarkScales.RemoveRange(db.MarkScales);
            await db.SaveChangesAsync();

            var seed = new EfMarkScaleRepository(db);
            await new MarkScaleService(seed, time).SaveLibrary(
            [
                new MarkScaleContent(firstId, "Alpha", MarkScale.StarterBands),
                new MarkScaleContent(secondId, "Beta", MarkScale.StarterBands)
            ]);
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var failing = new FailOnNthSaveChangesRepository(new EfMarkScaleRepository(db), failOnCall: 2);
            var service = new MarkScaleService(failing, time);

            var ex = Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveLibrary(
            [
                new MarkScaleContent(firstId, "Beta", MarkScale.StarterBands),
                new MarkScaleContent(secondId, "Alpha", MarkScale.StarterBands)
            ]));
            Assert.That(ex!.Message, Is.EqualTo("simulated phase-2 failure"));
            Assert.That(failing.SaveChangesCalls, Is.EqualTo(2));
        }

        await using (var db = new SqliteQuizDbContext(options))
        {
            var names = await db.MarkScales
                .OrderBy(scale => scale.Name)
                .Select(scale => scale.Name)
                .ToListAsync();
            Assert.That(names, Is.EqualTo(["Alpha", "Beta"]));
            Assert.That(names.Any(name => name.StartsWith("__ms_tmp_", StringComparison.Ordinal)), Is.False);
        }
    }

    private sealed class FailOnNthSaveChangesRepository : IMarkScaleRepository
    {
        private readonly IMarkScaleRepository _inner;

        public FailOnNthSaveChangesRepository(IMarkScaleRepository inner, int failOnCall)
        {
            _inner = inner;
            FailOnCall = failOnCall;
        }

        public int FailOnCall { get; }

        public int SaveChangesCalls { get; private set; }

        public Task<IReadOnlyList<MarkScale>> List(CancellationToken cancellationToken = default) =>
            _inner.List(cancellationToken);

        public Task<MarkScale?> GetById(Guid id, CancellationToken cancellationToken = default) =>
            _inner.GetById(id, cancellationToken);

        public Task<bool> Exists(Guid id, CancellationToken cancellationToken = default) =>
            _inner.Exists(id, cancellationToken);

        public Task<Guid?> GetDefaultId(CancellationToken cancellationToken = default) =>
            _inner.GetDefaultId(cancellationToken);

        public Task<MarkScale?> FindByName(string name, CancellationToken cancellationToken = default) =>
            _inner.FindByName(name, cancellationToken);

        public Task Add(MarkScale scale, CancellationToken cancellationToken = default) =>
            _inner.Add(scale, cancellationToken);

        public Task Remove(MarkScale scale, CancellationToken cancellationToken = default) =>
            _inner.Remove(scale, cancellationToken);

        public Task<int> CountQuizzesUsing(Guid markScaleId, CancellationToken cancellationToken = default) =>
            _inner.CountQuizzesUsing(markScaleId, cancellationToken);

        public Task SaveChanges(CancellationToken cancellationToken = default)
        {
            SaveChangesCalls++;
            if (SaveChangesCalls == FailOnCall)
            {
                throw new InvalidOperationException("simulated phase-2 failure");
            }

            return _inner.SaveChanges(cancellationToken);
        }

        public Task InTransaction(
            Func<CancellationToken, Task> action,
            CancellationToken cancellationToken = default) =>
            _inner.InTransaction(action, cancellationToken);
    }
}
