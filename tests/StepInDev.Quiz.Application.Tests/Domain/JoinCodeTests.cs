using StepInDev.Quiz.Domain;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class JoinCodeTests
{
    [Test]
    public void Generate_ReturnsValidCode()
    {
        var code = JoinCode.Generate();

        Assert.That(code, Has.Length.EqualTo(JoinCode.Length));
        Assert.That(JoinCode.IsValid(code), Is.True);
    }

    [Test]
    public void TryNormalize_TrimsAndUppercases()
    {
        var generated = JoinCode.Generate();
        var normalized = JoinCode.TryNormalize($"  {generated.ToLowerInvariant()}  ");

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
        Assert.That(JoinCode.TryNormalize(value), Is.Null);
    }
}
