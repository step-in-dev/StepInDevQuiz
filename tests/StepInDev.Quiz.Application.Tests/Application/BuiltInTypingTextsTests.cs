using StepInDev.Quiz.Application.Typing;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class BuiltInTypingTextsTests
{
    private static readonly (string Id, string AddedKeys)[] RuTouchSteps =
    [
        ("ru-touch-01", "аовл"),
        ("ru-touch-02", "ыд"),
        ("ru-touch-03", "фж"),
        ("ru-touch-04", "пр"),
        ("ru-touch-05", "кенг"),
        ("ru-touch-06", "имть"),
        ("ru-touch-07", "ушсб"),
        ("ru-touch-08", "цщчю"),
        ("ru-touch-09", "йяё"),
        ("ru-touch-10", "зхъэ")
    ];

    private static readonly (string Id, string AddedKeys)[] BeTouchSteps =
    [
        ("be-touch-01", "аовл"),
        ("be-touch-02", "ыд"),
        ("be-touch-03", "фж"),
        ("be-touch-04", "пр"),
        ("be-touch-05", "кенг"),
        ("be-touch-06", "імть"),
        ("be-touch-07", "ушсб"),
        ("be-touch-08", "цўчю"),
        ("be-touch-09", "йяё"),
        ("be-touch-10", "зх'э")
    ];

    private static readonly (string Id, string AddedKeys)[] EnTouchSteps =
    [
        ("en-touch-01", "fjdk"),
        ("en-touch-02", "asl"),
        ("en-touch-03", "gh"),
        ("en-touch-04", "ei"),
        ("en-touch-05", "rtuy"),
        ("en-touch-06", "opwq"),
        ("en-touch-07", "nmbv"),
        ("en-touch-08", "cx"),
        ("en-touch-09", "z")
    ];

    [Test]
    public void All_LoadsNinetyFivePureLayoutTextsWithUniqueCodes()
    {
        var catalog = new BuiltInTypingTexts();
        var all = catalog.All;

        Assert.That(all, Has.Count.EqualTo(95));
        Assert.That(all.Select(item => item.Id).Distinct().Count(), Is.EqualTo(95));
        Assert.That(all.Select(item => item.Code).Distinct().Count(), Is.EqualTo(95));
        Assert.That(catalog.ByLanguage(TypingLanguage.Ru), Has.Count.EqualTo(32));
        Assert.That(catalog.ByLanguage(TypingLanguage.En), Has.Count.EqualTo(31));
        Assert.That(catalog.ByLanguage(TypingLanguage.Be), Has.Count.EqualTo(32));

        foreach (var text in all)
        {
            Assert.That(JoinCode.IsBuiltInCode(text.Code), Is.True, text.Id);
            Assert.That(JoinCode.IsUserCode(text.Code), Is.False, text.Id);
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

    [Test]
    public void TouchTypingTrack_UnlocksKeysProgressivelyWithoutShiftOrPunctuation()
    {
        var catalog = new BuiltInTypingTexts();

        AssertProgressiveTrack(catalog, TypingLanguage.Ru, RuTouchSteps, "ru-touch-11", "ru-touch-12");
        AssertProgressiveTrack(catalog, TypingLanguage.Be, BeTouchSteps, "be-touch-11", "be-touch-12");
        AssertProgressiveTrack(catalog, TypingLanguage.En, EnTouchSteps, "en-touch-10", "en-touch-11");
    }

    private static void AssertProgressiveTrack(
        BuiltInTypingTexts catalog,
        TypingLanguage language,
        (string Id, string AddedKeys)[] letterSteps,
        string shiftStepId,
        string digitsStepId)
    {
        var unlocked = new HashSet<char> { ' ' };
        foreach (var (id, addedKeys) in letterSteps)
        {
            Assert.That(catalog.TryGetById(id, out var lesson), Is.True, id);
            Assert.That(lesson.Language, Is.EqualTo(language), id);
            Assert.That(lesson.Category, Is.EqualTo(TypingCategory.TouchTyping), id);

            foreach (var ch in addedKeys)
            {
                unlocked.Add(ch);
            }

            var lockedChars = lesson.Body.Where(ch => !unlocked.Contains(ch)).Distinct().ToArray();
            Assert.That(lockedChars, Is.Empty, $"{id} contains locked chars: {new string(lockedChars)}");

            var missingChars = addedKeys.Where(ch => !lesson.Body.Contains(ch)).ToArray();
            Assert.That(missingChars, Is.Empty, $"{id} omits newly added keys: {new string(missingChars)}");
        }

        Assert.That(catalog.TryGetById(shiftStepId, out var shiftStep), Is.True, shiftStepId);
        Assert.That(shiftStep.Category, Is.EqualTo(TypingCategory.TouchTyping), shiftStepId);
        Assert.That(shiftStep.Body.Any(char.IsUpper), Is.True, shiftStepId);
        Assert.That(shiftStep.Body.Any(char.IsPunctuation), Is.True, shiftStepId);

        Assert.That(catalog.TryGetById(digitsStepId, out var digitsStep), Is.True, digitsStepId);
        Assert.That(digitsStep.Category, Is.EqualTo(TypingCategory.TouchTyping), digitsStepId);
        Assert.That(digitsStep.Body.Any(char.IsDigit), Is.True, digitsStepId);
    }
}
