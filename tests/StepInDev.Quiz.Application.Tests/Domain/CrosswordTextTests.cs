using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class CrosswordTextTests
{
    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    [TestCase("Кроссворд")]
    [TestCase(" кроссворд ")]
    public void IsDefaultTitle_DefaultOrEmpty_IsTrue(string? title)
    {
        Assert.That(CrosswordText.IsDefaultTitle(title), Is.True);
    }

    [Test]
    public void IsDefaultTitle_Custom_IsFalse()
    {
        Assert.That(CrosswordText.IsDefaultTitle("Информатика"), Is.False);
    }
}
