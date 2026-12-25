using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class TypingTextNormalizerTests
{
    private static readonly char[] ExpectedUntypable = ['\n', '★', '\t', '—'];
    private static readonly char[] ExpectedLatinOffRu = ['H', 'e', 'l', 'o'];
    private static readonly char[] ExpectedNumeroOffEn = ['№'];
    private static readonly char[] ExpectedApostropheOffRu = ['\''];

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
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("Кот `сидит`", TypingLanguage.Ru),
            Is.EqualTo("Кот `сидит`"));
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("Кот `сядзіць`", TypingLanguage.Be),
            Is.EqualTo("Кот 'сядзіць'"));
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("Кот’ сидит на окне.", TypingLanguage.Ru),
            Is.EqualTo("Кот сидит на окне."));
        Assert.That(
            TypingTextNormalizer.NormalizeForKeyboard("Сям’я сядзела дома.", TypingLanguage.Be),
            Is.EqualTo("Сям'я сядзела дома."));
    }

    [Test]
    public void CanImproveByNormalize_WhenNormalizeRewritesOffLayoutChars()
    {
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("«Кот сидит»", TypingLanguage.Ru), Is.True);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Task № 14 needs practice.", TypingLanguage.En), Is.True);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Кот’ Hello!!!!", TypingLanguage.Ru), Is.True);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Кот’ сидит на окне.", TypingLanguage.Ru), Is.True);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Hello, world!!!!", TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Кот' сидит на окне.", TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.CanImproveByNormalize("Кот `сидит` на окне.", TypingLanguage.Ru), Is.False);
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
        Assert.That(TypingTextNormalizer.IsPureLayoutText(@"путь\к файлу", TypingLanguage.Ru), Is.True);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Прывітанне, свет!", TypingLanguage.Be), Is.True);
        Assert.That(TypingTextNormalizer.IsPureLayoutText(@"шлях\да файла", TypingLanguage.Be), Is.True);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Hello мир", TypingLanguage.En), Is.False);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Hello", TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("Прывітанне", TypingLanguage.Ru), Is.False);
        Assert.That(TypingTextNormalizer.IsPureLayoutText("привет", TypingLanguage.Be), Is.False);
    }

    [Test]
    public void FindOffLayoutChars_UsesTheTextLanguage()
    {
        Assert.That(
            TypingTextNormalizer.FindOffLayoutChars("Hello", TypingLanguage.Ru),
            Is.EqualTo(ExpectedLatinOffRu));
        Assert.That(
            TypingTextNormalizer.FindOffLayoutChars("Task № 14", TypingLanguage.En),
            Is.EqualTo(ExpectedNumeroOffEn));
        Assert.That(
            TypingTextNormalizer.FindOffLayoutChars("Кот' сидит", TypingLanguage.Ru),
            Is.EqualTo(ExpectedApostropheOffRu));
        Assert.That(TypingTextNormalizer.FindOffLayoutChars("Кот' сядзіць", TypingLanguage.Be), Is.Empty);
    }

    [TestCase(null, 0, 0)]
    [TestCase(0, 0, 0)]
    [TestCase(80, 80, 60)]
    [TestCase(106, 106, 80)]
    public void ComputeStats_EstimatesDurationAt80CharsPerMinute(int? length, int expectedChars, int expectedSeconds)
    {
        var body = length is null ? null : new string('а', length.Value);

        var stats = TypingTextNormalizer.ComputeStats(body);

        Assert.That(stats.CharCount, Is.EqualTo(expectedChars));
        Assert.That(stats.EstimatedSeconds, Is.EqualTo(expectedSeconds));
    }
}
