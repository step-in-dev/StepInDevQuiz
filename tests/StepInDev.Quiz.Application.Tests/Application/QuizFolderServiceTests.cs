using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizFolderServiceTests
{
    [Test]
    public async Task Create_ThenList_ReturnsFolder()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var service = new QuizFolderService(repository, time);

        var id = await service.Create("  Algebra  ");
        var list = await service.List();

        Assert.That(list, Has.Count.EqualTo(1));
        Assert.That(list[0].Id, Is.EqualTo(id));
        Assert.That(list[0].Name, Is.EqualTo("Algebra"));
    }

    [Test]
    public void Create_EmptyName_Throws()
    {
        var service = new QuizFolderService(new FakeQuizRepository(), new StubTimeProvider(DateTimeOffset.UtcNow));

        Assert.ThrowsAsync<InvalidQuizException>(() => service.Create("   "));
    }

    [Test]
    public async Task Create_DuplicateName_Throws()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var service = new QuizFolderService(new FakeQuizRepository(), time);
        await service.Create("Algebra");

        Assert.ThrowsAsync<InvalidQuizException>(() => service.Create("Algebra"));
    }

    [Test]
    public async Task Rename_UpdatesName()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var service = new QuizFolderService(new FakeQuizRepository(), time);
        var id = await service.Create("Algebra");

        time.UtcNow = time.UtcNow.AddMinutes(10);
        await service.Rename(id, "Geometry");
        var list = await service.List();

        Assert.That(list[0].Name, Is.EqualTo("Geometry"));
        Assert.That(list[0].UpdatedAt, Is.EqualTo(time.UtcNow));
    }

    [Test]
    public async Task Delete_RemovesQuizzesInFolder()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeQuizRepository();
        var folders = new QuizFolderService(repository, time);
        var quizService = new QuizService(repository, new FakeQuizImageRepository(), new FakeMarkScaleRepository(), new FakeNewQuizDefaultsStore(), time);
        var folderId = await folders.Create("Algebra");
        await quizService.Create(folderId);
        var rootQuizId = await quizService.Create();

        await folders.Delete(folderId);

        var library = await quizService.ListLibrary();
        var folderList = await folders.List();
        Assert.That(folderList, Is.Empty);
        Assert.That(library, Has.Count.EqualTo(1));
        Assert.That(library[0].Id, Is.EqualTo(rootQuizId));
        Assert.That(library[0].FolderId, Is.Null);
    }

    [Test]
    public void Delete_MissingFolder_Throws()
    {
        var service = new QuizFolderService(new FakeQuizRepository(), new StubTimeProvider(DateTimeOffset.UtcNow));
        var missingId = Guid.NewGuid();

        var ex = Assert.ThrowsAsync<QuizFolderNotFoundException>(() => service.Delete(missingId));

        Assert.That(ex!.FolderId, Is.EqualTo(missingId));
    }
}
