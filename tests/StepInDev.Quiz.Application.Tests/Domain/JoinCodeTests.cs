using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;
using StepInDev.Quiz.Domain.Typing;
using QuizAggregate = StepInDev.Quiz.Domain.Quizzes.Quiz;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class JoinCodeTests
{
    [Test]
    public void Generate_ReturnsValidUserCode()
    {
        var code = JoinCode.Generate();

        Assert.That(code, Has.Length.EqualTo(JoinCode.Length));
        Assert.That(JoinCode.IsValid(code), Is.True);
        Assert.That(JoinCode.IsUserCode(code), Is.True);
        Assert.That(JoinCode.IsBuiltInCode(code), Is.False);
    }

    [Test]
    public void TryNormalize_AcceptsUserAndBuiltInCodes_TrimsAndUppercases()
    {
        var generated = JoinCode.Generate();

        Assert.That(JoinCode.TryNormalize($"  {generated.ToLowerInvariant()}  "), Is.EqualTo(generated));
        Assert.That(JoinCode.TryNormalize("  28tr5  "), Is.EqualTo("28TR5"));
        Assert.That(JoinCode.TryNormalizeUserCode("  abcdef  "), Is.EqualTo("ABCDEF"));
        Assert.That(JoinCode.TryNormalizeUserCode("28TR5"), Is.Null);
        Assert.That(JoinCode.TryNormalizeBuiltInCode("  28tr5  "), Is.EqualTo("28TR5"));
        Assert.That(JoinCode.TryNormalizeBuiltInCode("ABCDEF"), Is.Null);
        Assert.That(JoinCode.IsBuiltInCode("28TR5"), Is.True);
        Assert.That(JoinCode.IsUserCode("28TR5"), Is.False);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("ABC")]
    [TestCase("ABCD")]
    [TestCase("ABCDEFG")]
    [TestCase("ABC0OI")]
    [TestCase("AB0IL")]
    public void TryNormalize_RejectsInvalid(string? value)
    {
        Assert.That(JoinCode.TryNormalize(value), Is.Null);
        Assert.That(JoinCode.IsValid(value), Is.False);
    }

    [Test]
    public void UserEntities_RejectBuiltInLengthCode()
    {
        var time = new StubTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
        const string builtInCode = "28TR5";

        var quizEx = Assert.Throws<InvalidQuizException>(() =>
            QuizAggregate.Create(time, code: builtInCode));
        var quizSetEx = Assert.Throws<InvalidQuizException>(() =>
            QuizAggregate.Create(time).SetCode(builtInCode, time.UtcNow));
        var crosswordEx = Assert.Throws<InvalidCrosswordException>(() =>
            Crossword.Create("Кот", folderId: null, SampleLayouts.Cat(), time, builtInCode));
        var textEx = Assert.Throws<InvalidTypingTextException>(() =>
            TypingText.Create("Текст", TypingLanguage.Ru, "Кот сидит дома.", null, time, builtInCode));
        var catalogEx = Assert.Throws<InvalidTypingTextException>(() =>
            TypingCatalogConfig.CreateDefault(builtInCode, time));

        Assert.That(quizEx!.Message, Is.EqualTo("Некорректный код теста."));
        Assert.That(quizSetEx!.Message, Is.EqualTo("Некорректный код теста."));
        Assert.That(crosswordEx!.Message, Is.EqualTo("Некорректный код кроссворда."));
        Assert.That(textEx!.Message, Is.EqualTo("Некорректный код текста."));
        Assert.That(catalogEx!.Message, Is.EqualTo("Некорректный код каталога текстов."));
    }
}
