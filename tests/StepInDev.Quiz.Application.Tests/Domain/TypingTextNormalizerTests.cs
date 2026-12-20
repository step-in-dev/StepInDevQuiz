using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class TypingTextNormalizerTests
{
    private static readonly char[] ExpectedUntypable = ['\n', '★', '\t', '—'];

    [Test]
    public void NormalizeForKeyboard_MapsTypographyAndWhitespace()
    {
        var normalized = TypingTextNormalizer.NormalizeForKeyboard(
            "«Кот» — тире… и\u00A0пробел\nещё",
            TypingLanguage.Ru);

        Assert.That(normalized, Is.EqualTo("\"Кот\" - тире... и пробел ещё"));
    }

    [Test]
    public void NormalizeForKeyboard_MapsNumeroOnlyForEnglish()
    {
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("№ 5", TypingLanguage.En),
            Is.EqualTo("# 5"));
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("№ 5", TypingLanguage.Ru),
            Is.EqualTo("№ 5"));
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("№ 5", TypingLanguage.Be),
            Is.EqualTo("№ 5"));
    }

    [Test]
    public void FindUntypableChars_ReportsDistinctOffendersIncludingBreaks()
    {
        var chars = TypingTextNormalizer.FindUntypableChars("кот\n★кот\t—");

        Assert.That(chars, Is.EqualTo(ExpectedUntypable));
    }

    [Test]
    public void IsPureLayoutText_AcceptsAndRejectsByLanguage()
    {
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Hello, world!", TypingLanguage.En), Is.True);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Привет, мир!", TypingLanguage.Ru), Is.True);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Прывітанне, свет!", TypingLanguage.Be), Is.True);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Hello мир", TypingLanguage.En), Is.False);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Hello", TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Прывітанне", TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("привет", TypingLanguage.Be), Is.False);
    }
}
