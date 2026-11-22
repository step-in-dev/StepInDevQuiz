using StepInDev.Quiz.Application;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Application.Tests.Infrastructure;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class JoinCodeServiceTests
{
    [Test]
    public async Task Resolve_ReturnsQuizThenCrosswordThenNone()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var crosswords = new FakeCrosswordRepository();
        var joinCodes = new JoinCodeService(quizzes, crosswords);
        var quiz = QuizAggregate.Create(time, code: "AAAAAA");
        await quizzes.Add(quiz);
        var crossword = Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "BBBBBB");
        await crosswords.Add(crossword);

        Assert.That(await joinCodes.Resolve("AAAAAA"), Is.EqualTo(JoinCodeTarget.Quiz));
        Assert.That(await joinCodes.Resolve("BBBBBB"), Is.EqualTo(JoinCodeTarget.Crossword));
        Assert.That(await joinCodes.Resolve("CCCCCC"), Is.EqualTo(JoinCodeTarget.None));
    }

    [Test]
    public async Task GenerateUnique_SkipsCodesTakenByQuizOrCrossword()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        var quizzes = new FakeQuizRepository();
        var crosswords = new FakeCrosswordRepository();
        var joinCodes = new JoinCodeService(quizzes, crosswords);
        await quizzes.Add(QuizAggregate.Create(time, code: "AAAAAA"));
        await crosswords.Add(Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, "BBBBBB"));

        var code = await joinCodes.GenerateUnique();

        Assert.That(JoinCode.IsValid(code), Is.True);
        Assert.That(code, Is.Not.EqualTo("AAAAAA"));
        Assert.That(code, Is.Not.EqualTo("BBBBBB"));
        Assert.That(await quizzes.IsCodeTaken(code), Is.False);
        Assert.That(await crosswords.IsCodeTaken(code), Is.False);
    }
}
