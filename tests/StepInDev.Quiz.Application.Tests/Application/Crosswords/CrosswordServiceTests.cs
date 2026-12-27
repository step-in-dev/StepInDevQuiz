using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class CrosswordServiceTests
{
    [Test]
    public async Task Create_ThenGet_ReturnsLayoutAndTitle()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var service = new CrosswordService(new FakeCrosswordRepository(), time);

        var id = await service.Create("Информатика", folderId: null, SampleLayouts.Cat());
        var details = await service.GetById(id);
        var library = await service.ListLibrary();

        Assert.That(details.Title, Is.EqualTo("Информатика"));
        Assert.That(JoinCode.IsValid(details.Code), Is.True);
        Assert.That(details.Layout.PlacedCount, Is.EqualTo(1));
        Assert.That(library, Has.Count.EqualTo(1));
        Assert.That(library[0].Id, Is.EqualTo(id));
        Assert.That(library[0].UpdatedAt, Is.EqualTo(time.UtcNow));
    }

    [Test]
    public async Task Update_ReplacesLayoutAndTitle_KeepsCode()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var service = new CrosswordService(new FakeCrosswordRepository(), time);
        var id = await service.Create("Старое", folderId: null, SampleLayouts.Cat());
        var original = await service.GetById(id);

        time.UtcNow = time.UtcNow.AddMinutes(10);
        await service.Update(id, "  Новое  ", SampleLayouts.CatAndCurrent());
        var details = await service.GetById(id);

        Assert.That(details.Title, Is.EqualTo("Новое"));
        Assert.That(details.Layout.PlacedCount, Is.EqualTo(2));
        Assert.That(details.Code, Is.EqualTo(original.Code));
        Assert.That(details.UpdatedAt, Is.EqualTo(time.UtcNow));
    }

    [Test]
    public void Update_UnknownId_Throws()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var service = new CrosswordService(new FakeCrosswordRepository(), time);
        var missing = Guid.NewGuid();

        var ex = Assert.ThrowsAsync<CrosswordNotFoundException>(() =>
            service.Update(missing, "Кот", SampleLayouts.Cat()));
        Assert.That(ex!.CrosswordId, Is.EqualTo(missing));
    }

    [Test]
    public async Task Rename_UpdatesTitleAndTimestamp()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var service = new CrosswordService(new FakeCrosswordRepository(), time);
        var id = await service.Create("Старое", folderId: null, SampleLayouts.Cat());

        time.UtcNow = time.UtcNow.AddMinutes(10);
        await service.Rename(id, "  Новое  ");
        var details = await service.GetById(id);

        Assert.That(details.Title, Is.EqualTo("Новое"));
        Assert.That(details.UpdatedAt, Is.EqualTo(time.UtcNow));
    }

    [Test]
    public async Task MoveToFolder_UpdatesFolderId()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeCrosswordRepository();
        var folders = new CrosswordFolderService(repository, time);
        var service = new CrosswordService(repository, time);
        var folderId = await folders.Create("7 класс");
        var id = await service.Create("Кот", folderId: null, SampleLayouts.Cat());

        await service.MoveToFolder(id, folderId);
        var details = await service.GetById(id);

        Assert.That(details.FolderId, Is.EqualTo(folderId));
    }

    [Test]
    public async Task FolderDelete_RemovesCrosswordsInFolder()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeCrosswordRepository();
        var folders = new CrosswordFolderService(repository, time);
        var service = new CrosswordService(repository, time);
        var folderId = await folders.Create("Алгебра");
        await service.Create("В папке", folderId, SampleLayouts.Cat());
        var rootId = await service.Create("В корне", folderId: null, SampleLayouts.Cat());

        await folders.Delete(folderId);

        var library = await service.ListLibrary();
        var folderList = await folders.List();
        Assert.That(folderList, Is.Empty);
        Assert.That(library, Has.Count.EqualTo(1));
        Assert.That(library[0].Id, Is.EqualTo(rootId));
        Assert.That(library[0].FolderId, Is.Null);
    }

    [Test]
    public void Create_DuplicateFolderName_Throws()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var folders = new CrosswordFolderService(new FakeCrosswordRepository(), time);

        Assert.DoesNotThrowAsync(() => folders.Create("Алгебра"));
        var ex = Assert.ThrowsAsync<InvalidCrosswordException>(() => folders.Create("Алгебра"));
        Assert.That(ex!.Message, Is.EqualTo("Папка «Алгебра» уже существует."));
    }

    [Test]
    public async Task RegenerateCode_ChangesLookupKey()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeCrosswordRepository();
        var service = new CrosswordService(repository, time);
        var id = await service.Create("Кот", folderId: null, SampleLayouts.Cat());
        var original = (await service.GetById(id)).Code;

        time.UtcNow = time.UtcNow.AddMinutes(1);
        var regenerated = await service.RegenerateCode(id);
        var details = await service.GetById(id);

        Assert.That(regenerated, Is.Not.EqualTo(original));
        Assert.That(JoinCode.IsValid(regenerated), Is.True);
        Assert.That(details.Code, Is.EqualTo(regenerated));
        Assert.That(details.UpdatedAt, Is.EqualTo(time.UtcNow));
        Assert.That(await repository.GetByCode(original), Is.Null);
        Assert.That((await repository.GetByCode(regenerated))?.Id, Is.EqualTo(id));
    }

    [Test]
    public async Task Create_WithJoinCodeService_DoesNotReuseQuizCode()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var crosswords = new FakeCrosswordRepository();
        var joinCodes = new JoinCodeService(
            new FakeJoinCodeRepository(quizzes, crosswords, new FakeTypingTextRepository()),
            new BuiltInTypingTexts(),
            new BuiltInCrosswords());
        await quizzes.Add(QuizAggregate.Create(time, code: "AAAAAA"));
        var service = new CrosswordService(crosswords, time, joinCodes);

        var id = await service.Create("Кот", folderId: null, SampleLayouts.Cat());
        var details = await service.GetById(id);

        Assert.That(details.Code, Is.Not.EqualTo("AAAAAA"));
        Assert.That(JoinCode.IsValid(details.Code), Is.True);
        Assert.That(await quizzes.IsCodeTaken(details.Code), Is.False);
    }
}
