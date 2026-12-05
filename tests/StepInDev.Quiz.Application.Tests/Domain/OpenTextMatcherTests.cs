using System.Globalization;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class OpenTextMatcherTests
{
    [Test]
    public void Text_IsCaseInsensitiveAndCollapsesWhitespace()
    {
        Assert.That(OpenTextMatcher.IsMatch("  Paris  ", "paris", null), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("New   York", "New York", null), Is.True);
        Assert.That(
            OpenTextMatcher.IsMatch("Paris", "paris", new OpenTextRule(CaseSensitive: true)),
            Is.False);
    }

    [Test]
    public void Text_TreatsYoAndYeAsEqual()
    {
        Assert.That(OpenTextMatcher.IsMatch("ёлка", "елка", null), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("Ёлка", "Елка", new OpenTextRule(CaseSensitive: true)), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("Ёлка", "елка", new OpenTextRule(CaseSensitive: true)), Is.False);
    }

    [Test]
    public void Text_MatchesAdditionalAcceptedAnswers()
    {
        var rule = new OpenTextRule(AdditionalAcceptedAnswers: ["Париж", "paris"]);
        Assert.That(OpenTextMatcher.IsMatch("париж", "Paris", rule), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("London", "Paris", rule), Is.False);
    }

    [Test]
    public void Numeric_AcceptsDotCommaAndScale()
    {
        Assert.That(OpenTextMatcher.IsMatch("42", "42.0", new OpenTextRule(OpenTextMode.Numeric)), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("42,0", "42.0", new OpenTextRule(OpenTextMode.Numeric)), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("+ 42", "42", new OpenTextRule(OpenTextMode.Numeric)), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("-3", "-3.0", new OpenTextRule(OpenTextMode.Numeric)), Is.True);
    }

    [Test]
    public void Numeric_ToleranceIncludesBoundaryAndRejectsOutside()
    {
        var rule = new OpenTextRule(OpenTextMode.Numeric, NumericTolerance: 0.01m);
        Assert.That(OpenTextMatcher.IsMatch("3.13", "3.14", rule), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("3.15", "3.14", rule), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("3.129", "3.14", rule), Is.False);
        Assert.That(OpenTextMatcher.IsMatch("3.151", "3.14", rule), Is.False);
    }

    [Test]
    public void Numeric_RejectsMixedSeparatorsAndGarbage()
    {
        var rule = new OpenTextRule(OpenTextMode.Numeric);
        Assert.That(OpenTextMatcher.TryParseNumber("1, 2", out _), Is.False);
        Assert.That(OpenTextMatcher.IsMatch("1, 2", "1.2", rule), Is.False);
        Assert.That(OpenTextMatcher.IsMatch("abc", "1", rule), Is.False);
        Assert.That(OpenTextMatcher.TryParseNumber("3.1.4", out _), Is.False);
        Assert.That(OpenTextMatcher.TryParseNumber("3,14.0", out _), Is.False);
    }

    [Test]
    public void ProgramOutput_NormalizesLineEndingsAndTrailingWhitespace()
    {
        var rule = new OpenTextRule(OpenTextMode.ProgramOutput);
        Assert.That(OpenTextMatcher.IsMatch("a\r\nb\r", "a\nb", rule), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("a  \nb\t\n\n", "a\nb", rule), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("A\nb", "a\nb", rule), Is.False);
    }

    [Test]
    public void ProgramOutput_IgnoreWhitespaceStripsSpacesInsideLines()
    {
        var rule = new OpenTextRule(OpenTextMode.ProgramOutput, IgnoreWhitespace: true);
        Assert.That(OpenTextMatcher.IsMatch("[1, 2]", "[1,2]", rule), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("[1,2]\n3", "[1, 2]\n3", rule), Is.True);
        Assert.That(OpenTextMatcher.IsMatch("[1,2]\n4", "[1,2]\n3", rule), Is.False);
    }

    [Test]
    public void NormalizeForGrouping_CollapsesNumericAndTextVariants()
    {
        Assert.That(
            OpenTextMatcher.NormalizeForGrouping(" 42.0 ", new OpenTextRule(OpenTextMode.Numeric)),
            Is.EqualTo(OpenTextMatcher.NormalizeForGrouping("42,0", new OpenTextRule(OpenTextMode.Numeric))));
        Assert.That(OpenTextMatcher.NormalizeForGrouping("  Paris  ", null), Is.EqualTo("Paris"));
        Assert.That(
            OpenTextMatcher.NormalizeForGrouping("  Paris  ", null),
            Is.EqualTo(OpenTextMatcher.NormalizeForGrouping("paris", null)).IgnoreCase);
    }

    [Test]
    public void Numeric_DoesNotThrowOnOverflowingDifference()
    {
        var huge = decimal.MaxValue.ToString(CultureInfo.InvariantCulture);
        Assert.That(
            OpenTextMatcher.IsMatch(huge, "-1", new OpenTextRule(OpenTextMode.Numeric)),
            Is.False);
    }

    [Test]
    public void GroupingKey_CollapsesNumericScaleAndRespectsCase()
    {
        var numeric = new OpenTextRule(OpenTextMode.Numeric);
        Assert.That(OpenTextMatcher.GroupingKey("42.0", numeric), Is.EqualTo("42"));
        Assert.That(OpenTextMatcher.GroupingKey("42,00", numeric), Is.EqualTo("42"));
        Assert.That(OpenTextMatcher.GroupingKey("-0.0", numeric), Is.EqualTo("0"));
        Assert.That(OpenTextMatcher.GroupingKey("Нет", numeric), Is.EqualTo(OpenTextMatcher.GroupingKey("нет", numeric)));
        Assert.That(OpenTextMatcher.GroupingKey("нет", numeric), Is.EqualTo(OpenTextMatcher.GroupingKey("Нет", numeric)));

        var sensitive = new OpenTextRule(CaseSensitive: true);
        Assert.That(
            OpenTextMatcher.GroupingKey("True", sensitive),
            Is.Not.EqualTo(OpenTextMatcher.GroupingKey("true", sensitive)));
        Assert.That(OpenTextMatcher.GroupingKey("True", null), Is.EqualTo(OpenTextMatcher.GroupingKey("true", null)));
    }

    [Test]
    public void NormalizeForStorage_DropsFlagsHiddenByMode()
    {
        Assert.That(
            new OpenTextRule(OpenTextMode.Text, IgnoreWhitespace: true).NormalizeForStorage(),
            Is.Null);
        var numeric = new OpenTextRule(OpenTextMode.Numeric, CaseSensitive: true, NumericTolerance: 0.1m)
            .NormalizeForStorage();
        Assert.That(numeric!.CaseSensitive, Is.False);
        Assert.That(numeric.NumericTolerance, Is.EqualTo(0.1m));
        Assert.That(
            new OpenTextRule(OpenTextMode.ProgramOutput, NumericTolerance: 1m).NormalizeForStorage()!.NumericTolerance,
            Is.Null);
        Assert.That(
            new OpenTextRule(OpenTextMode.Numeric, AdditionalAcceptedAnswers: []).NormalizeForStorage()!
                .AdditionalAcceptedAnswers,
            Is.Null);
    }

    [Test]
    public void GroupingKey_NumericIgnoresLeakedCaseSensitiveFlag()
    {
        var leaked = new OpenTextRule(OpenTextMode.Numeric, CaseSensitive: true);
        Assert.That(OpenTextMatcher.GroupingKey("Нет", leaked), Is.EqualTo(OpenTextMatcher.GroupingKey("нет", leaked)));
    }

    [Test]
    public void TryPrepareAcceptedAnswer_RejectsNonNumericAndKeepsProgramIndent()
    {
        Assert.That(
            OpenTextMatcher.TryPrepareAcceptedAnswer("42 см", new OpenTextRule(OpenTextMode.Numeric), out _),
            Is.False);
        Assert.That(
            OpenTextMatcher.TryPrepareAcceptedAnswer(
                "  hello",
                new OpenTextRule(OpenTextMode.ProgramOutput),
                out var canonical),
            Is.True);
        Assert.That(canonical, Is.EqualTo("  hello"));
    }
}
