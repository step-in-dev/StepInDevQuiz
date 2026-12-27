using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class TypingTextServiceTests
{
    [Test]
    public async Task CreateUpdateDuplicateAndDelete_RoundTrip()
    {
        var (service, folders, builtIn) = CreateServices();
        var folderId = await folders.Create("Школа");
        var id = await service.Create("Черновик", TypingLanguage.Ru, "коротко", folderId);
        var created = await service.GetById(id);

        Assert.That(created.Title, Is.EqualTo("Черновик"));
        Assert.That(created.FolderId, Is.EqualTo(folderId));
        Assert.That(created.Code, Has.Length.EqualTo(6));

        await service.Update(id, "Готовый", TypingLanguage.Ru, "Кот сидит на тёплом окне.");
        var updated = await service.GetById(id);
        Assert.That(updated.Title, Is.EqualTo("Готовый"));
        Assert.That(updated.Body, Is.EqualTo("Кот сидит на тёплом окне."));

        Assert.That(builtIn.TryGetById("ru-warmup-01", out var warmup), Is.True);
        var copyId = await service.DuplicateBuiltIn(warmup.Id, folderId);
        var copy = await service.GetById(copyId);
        Assert.That(copy.Title, Is.EqualTo(warmup.Title));
        Assert.That(copy.Body, Is.EqualTo(warmup.Body));
        Assert.That(copy.Code, Is.Not.EqualTo(warmup.Code));

        var library = await service.ListLibrary();
        Assert.That(library, Has.Count.EqualTo(2));

        await service.Delete(id);
        Assert.That(await service.ListLibrary(), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task DuplicateBuiltIn_UnknownId_Throws()
    {
        var (service, _, _) = CreateServices();
        var ex = Assert.ThrowsAsync<TypingTextNotFoundException>(
            () => service.DuplicateBuiltIn("missing-id", folderId: null));
        Assert.That(ex!.Message, Is.EqualTo("Встроенный текст «missing-id» не найден."));
        await Task.CompletedTask;
    }

    private static (TypingTextService Service, TypingFolderService Folders, BuiltInTypingTexts BuiltIn)
        CreateServices()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero));
        var repository = new FakeTypingTextRepository();
        var builtIn = new BuiltInTypingTexts();
        var joinCodes = new JoinCodeService(
            new FakeJoinCodeRepository(
                new FakeQuizRepository(),
                new FakeCrosswordRepository(),
                repository),
            builtIn,
            new BuiltInCrosswords());
        return (
            new TypingTextService(repository, builtIn, time, joinCodes),
            new TypingFolderService(repository, time),
            builtIn);
    }
}
