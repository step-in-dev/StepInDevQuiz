using System.Text;
using StepInDev.Quiz.Domain;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class ScriptLetterCountsTests
{
    [Test]
    public void Count_NfdBelarusian_RecognizesExclusiveLetters()
    {
        var counts = ScriptLetterCounts.Count("Быў жоўты колер".Normalize(NormalizationForm.FormD));

        Assert.That(counts.BelarusianExclusive, Is.EqualTo(2));
        Assert.That(counts.PrefersBelarusian, Is.True);
    }

    [Test]
    public void Count_UnpairedSurrogate_StillComposesNeighboringText()
    {
        var text = "Быў".Normalize(NormalizationForm.FormD)
            + '\uD800'
            + " жоўты".Normalize(NormalizationForm.FormD);
        var counts = ScriptLetterCounts.Count(text);

        Assert.That(counts.PrefersBelarusian, Is.True);
    }

    [Test]
    public void Add_AccumulatesExclusiveLettersAcrossSamples()
    {
        var counts = ScriptLetterCounts.Count("8. Цыкл for")
            .Add("Колькі разоў выканаецца цыкл?");

        Assert.That(counts.PrefersBelarusian, Is.True);
        Assert.That(counts.Latin, Is.GreaterThan(0));
    }
}
