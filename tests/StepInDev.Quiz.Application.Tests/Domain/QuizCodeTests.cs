using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class QuizCodeTests
{
    [Test]
    public void Generate_ReturnsValidCode()
    {
        var code = QuizCode.Generate();

        Assert.That(code, Has.Length.EqualTo(QuizCode.Length));
        Assert.That(QuizCode.IsValid(code), Is.True);
    }

    [Test]
    public void TryNormalize_TrimsAndUppercases()
    {
        var generated = QuizCode.Generate();
        var normalized = QuizCode.TryNormalize($"  {generated.ToLowerInvariant()}  ");

        Assert.That(normalized, Is.EqualTo(generated));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("ABC")]
    [TestCase("ABCDEFG")]
    [TestCase("ABC0OI")]
    public void TryNormalize_RejectsInvalid(string? value)
    {
        Assert.That(QuizCode.TryNormalize(value), Is.Null);
    }
}
