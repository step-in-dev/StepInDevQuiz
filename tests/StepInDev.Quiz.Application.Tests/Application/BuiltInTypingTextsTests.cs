using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class BuiltInTypingTextsTests
{
    [Test]
    public void All_LoadsSixtyPureLayoutTextsWithUniqueCodes()
    {
        var catalog = new BuiltInTypingTexts();
        var all = catalog.All;

        Assert.That(all, Has.Count.EqualTo(60));
        Assert.That(all.Select(item => item.Id).Distinct().Count(), Is.EqualTo(60));
        Assert.That(all.Select(item => item.Code).Distinct().Count(), Is.EqualTo(60));
        Assert.That(catalog.ByLanguage(TypingLanguage.Ru), Has.Count.EqualTo(20));
        Assert.That(catalog.ByLanguage(TypingLanguage.En), Has.Count.EqualTo(20));
        Assert.That(catalog.ByLanguage(TypingLanguage.Be), Has.Count.EqualTo(20));

        foreach (var text in all)
        {
            Assert.That(JoinCode.IsValid(text.Code), Is.True, text.Id);
            Assert.That(text.Body.Length, Is.GreaterThanOrEqualTo(TypingLimits.MinBodyLength), text.Id);
            Assert.That(
                TypingTextNormalizer.IsPureLayoutText(text.Body, text.Language),
                Is.True,
                text.Id);
            Assert.That(catalog.TryGetById(text.Id, out var byId), Is.True);
            Assert.That(byId.Code, Is.EqualTo(text.Code));
            Assert.That(catalog.TryGetByCode(text.Code, out var byCode), Is.True);
            Assert.That(byCode.Id, Is.EqualTo(text.Id));
            Assert.That(catalog.IsCodeTaken(text.Code), Is.True);
        }
    }
}
