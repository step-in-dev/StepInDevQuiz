using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class TypingLanguageDetectorTests
{
    [Test]
    public void TryDetectLanguage_DetectsRuEnBeAndFallsBackOnNonLetters()
    {
        Assert.That(TypingLanguageDetector.TryDetectLanguage("Привет, мир!", out var ru), Is.True);
        Assert.That(ru, Is.EqualTo(TypingLanguage.Ru));

        Assert.That(TypingLanguageDetector.TryDetectLanguage("Hello, world!", out var en), Is.True);
        Assert.That(en, Is.EqualTo(TypingLanguage.En));

        Assert.That(TypingLanguageDetector.TryDetectLanguage("Прывітанне, мой сябар!", out var be), Is.True);
        Assert.That(be, Is.EqualTo(TypingLanguage.Be));

        Assert.That(TypingLanguageDetector.TryDetectLanguage("12345 !?", out var fallback), Is.False);
        Assert.That(fallback, Is.EqualTo(TypingLanguage.Ru));
    }

    [Test]
    public void SuggestLanguageSwitch_SuggestsMatchingTargetForFullPassages()
    {
        Assert.That(
            TypingLanguageDetector.SuggestLanguageSwitch("Hello, world!!!!", TypingLanguage.Ru),
            Is.EqualTo(TypingLanguage.En));
        Assert.That(
            TypingLanguageDetector.SuggestLanguageSwitch("Прывітанне, мой сябар і ўсе астатнія.", TypingLanguage.Ru),
            Is.EqualTo(TypingLanguage.Be));
        Assert.That(
            TypingLanguageDetector.SuggestLanguageSwitch("Привет, мой дорогой друг!", TypingLanguage.En),
            Is.EqualTo(TypingLanguage.Ru));
        Assert.That(
            TypingLanguageDetector.SuggestLanguageSwitch("Привет, мир и щит с подъёмом.", TypingLanguage.Be),
            Is.EqualTo(TypingLanguage.Ru));
    }

    [Test]
    public void SuggestLanguageSwitch_DoesNotSuggestForSingleHomoglyphOrAmbiguousMix()
    {
        Assert.That(
            TypingLanguageDetector.SuggestLanguageSwitch("Привет, мир! Это просто e тест.", TypingLanguage.Ru),
            Is.Null);
        Assert.That(
            TypingLanguageDetector.SuggestLanguageSwitch("Кот’ Hello!!!!", TypingLanguage.Ru),
            Is.Null);
        Assert.That(
            TypingLanguageDetector.SuggestLanguageSwitch("Кот сидит на окне.", TypingLanguage.Ru),
            Is.Null);
        Assert.That(
            TypingLanguageDetector.SuggestLanguageSwitch("Слова і ў и @", TypingLanguage.Ru),
            Is.Null);
    }
}
