using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class MarkScaleServiceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task SaveLibrary_InsertsUpdatesAndDeletes()
    {
        var repository = new FakeMarkScaleRepository();
        var service = new MarkScaleService(repository, new StubTimeProvider(Now));
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();

        await service.SaveLibrary(
        [
            Content(firstId, "Первая"),
            Content(secondId, "Вторая")
        ]);

        Assert.That(await repository.List(), Has.Count.EqualTo(2));

        await service.SaveLibrary(
        [
            Content(firstId, "Обновлённая"),
            Content(Guid.NewGuid(), "Третья")
        ]);

        var listed = await service.List();
        Assert.That(listed.Select(scale => scale.Name), Is.EquivalentTo(["Обновлённая", "Третья"]));
        Assert.That(await repository.Exists(secondId), Is.False);
    }

    [Test]
    public async Task SaveLibrary_RejectsDuplicateNames()
    {
        var service = new MarkScaleService(new FakeMarkScaleRepository(), new StubTimeProvider(Now));

        var ex = Assert.ThrowsAsync<InvalidQuizException>(() => service.SaveLibrary(
        [
            Content(Guid.NewGuid(), "Одинаковая"),
            Content(Guid.NewGuid(), "одинаковая")
        ]));

        Assert.That(ex!.Message, Is.EqualTo("Шкала «Одинаковая» уже существует."));
    }

    [Test]
    public async Task SaveLibrary_PreservesDefaultFlag_IgnoresContentSnapshot()
    {
        var repository = new FakeMarkScaleRepository();
        var defaultId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        await repository.Add(MarkScale.Create(defaultId, "A", MarkScale.StarterBands, Now, isDefaultForNewQuizzes: true));
        await repository.Add(MarkScale.Create(otherId, "B", MarkScale.StarterBands, Now));
        var service = new MarkScaleService(repository, new StubTimeProvider(Now));

        await service.SaveLibrary(
        [
            Content(defaultId, "A", isDefault: false),
            Content(otherId, "B", isDefault: true)
        ]);

        Assert.That((await repository.GetById(defaultId))!.IsDefaultForNewQuizzes, Is.True);
        Assert.That((await repository.GetById(otherId))!.IsDefaultForNewQuizzes, Is.False);
        Assert.That(await repository.GetDefaultId(), Is.EqualTo(defaultId));
    }

    [Test]
    public async Task SaveLibrary_SwapsNames()
    {
        var repository = new FakeMarkScaleRepository();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        await repository.Add(MarkScale.Create(firstId, "A", MarkScale.StarterBands, Now));
        await repository.Add(MarkScale.Create(secondId, "B", MarkScale.StarterBands, Now));
        var service = new MarkScaleService(repository, new StubTimeProvider(Now));

        await service.SaveLibrary(
        [
            Content(firstId, "B"),
            Content(secondId, "A")
        ]);

        Assert.That((await repository.GetById(firstId))!.Name, Is.EqualTo("B"));
        Assert.That((await repository.GetById(secondId))!.Name, Is.EqualTo("A"));
    }

    [Test]
    public async Task SetDefaultForNewQuizzes_ClearsPreviousDefault()
    {
        var repository = new FakeMarkScaleRepository();
        var first = MarkScale.Create(Guid.NewGuid(), "A", MarkScale.StarterBands, Now, isDefaultForNewQuizzes: true);
        var second = MarkScale.Create(Guid.NewGuid(), "B", MarkScale.StarterBands, Now);
        await repository.Add(first);
        await repository.Add(second);
        var service = new MarkScaleService(repository, new StubTimeProvider(Now));

        await service.SetDefaultForNewQuizzes(second.Id);

        Assert.That(await repository.GetDefaultId(), Is.EqualTo(second.Id));
        Assert.That((await repository.GetById(first.Id))!.IsDefaultForNewQuizzes, Is.False);

        await service.SetDefaultForNewQuizzes(null);
        Assert.That(await repository.GetDefaultId(), Is.Null);
    }

    [Test]
    public async Task QuizService_Create_UsesDefaultScale()
    {
        var scaleId = Guid.NewGuid();
        var markScales = new FakeMarkScaleRepository(
            MarkScale.Create(scaleId, "Десятибалльная", MarkScale.StarterBands, Now, isDefaultForNewQuizzes: true));
        var quizService = new QuizService(
            new FakeQuizRepository(),
            new FakeQuizImageRepository(),
            markScales,
            new FakeNewQuizDefaultsStore(),
            new StubTimeProvider(Now));

        var content = await quizService.GetById(await quizService.Create());

        Assert.That(content.MarkScaleId, Is.EqualTo(scaleId));
    }

    [Test]
    public async Task QuizService_Save_ClearsMissingScaleId()
    {
        var markScales = new FakeMarkScaleRepository();
        var quizzes = new FakeQuizRepository();
        var quizService = new QuizService(
            quizzes,
            new FakeQuizImageRepository(),
            markScales,
            new FakeNewQuizDefaultsStore(),
            new StubTimeProvider(Now));
        var id = await quizService.Create();
        var existing = await quizService.GetById(id);

        await quizService.Save(existing with { MarkScaleId = Guid.NewGuid() });

        var saved = await quizService.GetById(id);
        Assert.That(saved.MarkScaleId, Is.Null);
    }

    private static MarkScaleContent Content(Guid id, string name, bool isDefault = false) =>
        new(id, name, MarkScale.StarterBands, isDefault);
}
