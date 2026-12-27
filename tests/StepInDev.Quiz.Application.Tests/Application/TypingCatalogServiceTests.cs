using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Typing;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class TypingCatalogServiceTests
{
    [Test]
    public async Task GetSettings_CreatesSingletonThenUpdatesAndRegenerates()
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
        var service = new TypingCatalogService(repository, joinCodes, time);

        var created = await service.GetSettings();
        Assert.That(created.Code, Has.Length.EqualTo(6));
        Assert.That(created.EnableRu, Is.True);
        Assert.That(created.ShowBuiltIn, Is.True);
        Assert.That(created.ShowCustom, Is.False);

        var again = await service.GetSettings();
        Assert.That(again.Code, Is.EqualTo(created.Code));

        await service.UpdateSettings(new UpdateTypingCatalogSettingsRequest(
            EnableRu: true,
            EnableEn: false,
            EnableBe: true,
            ShowBuiltIn: false,
            ShowCustom: true));
        var updated = await service.GetSettings();
        Assert.That(updated.EnableEn, Is.False);
        Assert.That(updated.ShowBuiltIn, Is.False);
        Assert.That(updated.ShowCustom, Is.True);

        var regenerated = await service.RegenerateCode();
        Assert.That(regenerated, Is.Not.EqualTo(created.Code));
        Assert.That((await service.GetSettings()).Code, Is.EqualTo(regenerated));
    }
}
