using StepInDev.Quiz.Desktop;

namespace StepInDev.Quiz.Desktop.Tests;

[TestFixture]
public sealed class ExceptionTextTests
{
    [Test]
    public void Format_PrefersInnermostExceptionMessage()
    {
        var inner = new InvalidOperationException("UNIQUE constraint failed: Quizzes.Code");
        var outer = new InvalidOperationException(
            "An error occurred while saving the entity changes. See the inner exception for details.",
            inner);

        Assert.That(ExceptionText.Format(outer), Is.EqualTo("UNIQUE constraint failed: Quizzes.Code"));
    }

    [Test]
    public void Format_FallsBackToTypeNameWhenMessageEmpty()
    {
        var ex = new InvalidOperationException("   ", new InvalidOperationException(string.Empty));

        Assert.That(ExceptionText.Format(ex), Is.EqualTo(nameof(InvalidOperationException)));
    }
}
