using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizDocxPlainTextTests
{
    private static readonly string[] FenceBodyLines =
    [
        "What does this print?",
        "a = 2",
        "print(a + 2)"
    ];

    private static readonly string[] MixedProseLines =
    [
        "Look at this:",
        "x = 1",
        "y = 2",
        "What is y?"
    ];

    private static readonly string[] PrefixedMultiline = ["А. first", "second"];

    [Test]
    public void Normalize_StripsFenceAndKeepsBodyNewlines()
    {
        var input = "What does this print?\n```\na = 2\nprint(a + 2)\n```";

        var normalized = QuizDocxPlainText.Normalize(input);
        var lines = QuizDocxPlainText.ToLines(normalized);

        Assert.That(normalized, Does.Not.Contain("```"));
        Assert.That(lines, Is.EqualTo(FenceBodyLines));
    }

    [Test]
    public void Normalize_KeepsInlineBackticks()
    {
        Assert.That(
            QuizDocxPlainText.Normalize("Use `print(x)` here"),
            Is.EqualTo("Use `print(x)` here"));
    }

    [Test]
    public void Normalize_MixedProseFenceAndTrailingSentence()
    {
        var input = "Look at this:\n```python\nx = 1\ny = 2\n```\nWhat is y?";

        var lines = QuizDocxPlainText.ToLines(QuizDocxPlainText.Normalize(input));

        Assert.That(lines, Is.EqualTo(MixedProseLines));
    }

    [Test]
    public void Normalize_RemovesUnmatchedFenceMarkers()
    {
        Assert.That(
            QuizDocxPlainText.Normalize("broken ``` fence"),
            Is.EqualTo("broken  fence"));
    }

    [Test]
    public void PrefixedLines_ExpandsMultilineBody()
    {
        var lines = QuizDocxPlainText.PrefixedLines("А.", "first\nsecond");

        Assert.That(lines, Is.EqualTo(PrefixedMultiline));
    }
}
