using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Typing;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class JoinCodeServiceTests
{
    [Test]
    public async Task Resolve_ReturnsQuizThenCrosswordThenTypingThenCatalogThenNone()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var crosswords = new FakeCrosswordRepository();
        var typing = new FakeTypingTextRepository();
        var builtIn = new BuiltInTypingTexts();
        var builtInCrosswords = new BuiltInCrosswords();
        var joinCodes = new JoinCodeService(
            new FakeJoinCodeRepository(quizzes, crosswords, typing),
            builtIn,
            builtInCrosswords);
        var quiz = QuizAggregate.Create(time, code: "AAAAAA");
        await quizzes.Add(quiz);
        var crossword = Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "BBBBBB");
        await crosswords.Add(crossword);
        await typing.Add(TypingText.Create("Текст", TypingLanguage.Ru, "текст для печати", null, time, "CCCCCC"));
        await typing.AddCatalogConfig(TypingCatalogConfig.CreateDefault("DDDDDD", time));
        Assert.That(builtIn.TryGetById("ru-warmup-01", out var warmup), Is.True);
        var builtInCrossword = builtInCrosswords.All[0];

        Assert.That(await joinCodes.Resolve("AAAAAA"), Is.EqualTo(JoinCodeTarget.Quiz));
        Assert.That(await joinCodes.Resolve("BBBBBB"), Is.EqualTo(JoinCodeTarget.Crossword));
        Assert.That(await joinCodes.Resolve(builtInCrossword.Code), Is.EqualTo(JoinCodeTarget.Crossword));
        Assert.That(
            await joinCodes.Resolve($"  {builtInCrossword.Code.ToLowerInvariant()}  "),
            Is.EqualTo(JoinCodeTarget.Crossword));
        Assert.That(await joinCodes.Resolve("CCCCCC"), Is.EqualTo(JoinCodeTarget.TypingText));
        Assert.That(await joinCodes.Resolve(warmup.Code), Is.EqualTo(JoinCodeTarget.TypingText));
        Assert.That(await joinCodes.Resolve($"  {warmup.Code.ToLowerInvariant()}  "), Is.EqualTo(JoinCodeTarget.TypingText));
        Assert.That(await joinCodes.Resolve("ZZZZZ"), Is.EqualTo(JoinCodeTarget.None));
        Assert.That(await joinCodes.Resolve("DDDDDD"), Is.EqualTo(JoinCodeTarget.TypingCatalog));
        Assert.That(await joinCodes.Resolve("EEEEEE"), Is.EqualTo(JoinCodeTarget.None));
        Assert.That(await joinCodes.Resolve("ABCD"), Is.EqualTo(JoinCodeTarget.None));
    }

    [Test]
    public async Task GenerateUnique_SkipsCodesTakenByQuizCrosswordTypingOrCatalog()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var crosswords = new FakeCrosswordRepository();
        var typing = new FakeTypingTextRepository();
        var builtIn = new BuiltInTypingTexts();
        var joinCodes = new JoinCodeService(
            new FakeJoinCodeRepository(quizzes, crosswords, typing),
            builtIn,
            new BuiltInCrosswords());
        await quizzes.Add(QuizAggregate.Create(time, code: "AAAAAA"));
        await crosswords.Add(Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "BBBBBB"));
        await typing.Add(TypingText.Create("Текст", TypingLanguage.Ru, "текст для печати", null, time, "CCCCCC"));
        await typing.AddCatalogConfig(TypingCatalogConfig.CreateDefault("DDDDDD", time));

        var code = await joinCodes.GenerateUnique();

        Assert.That(JoinCode.IsUserCode(code), Is.True);
        Assert.That(JoinCode.IsBuiltInCode(code), Is.False);
        Assert.That(code, Is.Not.EqualTo("AAAAAA"));
        Assert.That(code, Is.Not.EqualTo("BBBBBB"));
        Assert.That(code, Is.Not.EqualTo("CCCCCC"));
        Assert.That(code, Is.Not.EqualTo("DDDDDD"));
        Assert.That(await quizzes.IsCodeTaken(code), Is.False);
        Assert.That(await crosswords.IsCodeTaken(code), Is.False);
        Assert.That(await typing.GetByCode(code), Is.Null);
        Assert.That(builtIn.IsCodeTaken(code), Is.False);
        Assert.That((await typing.GetCatalogConfig())?.Code, Is.Not.EqualTo(code));
    }
}
