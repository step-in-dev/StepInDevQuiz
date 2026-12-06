using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
[SetCulture("ru-RU")]
public sealed class NaturalStringComparerTests
{
    private static readonly NaturalStringComparer Comparer = NaturalStringComparer.CurrentCultureIgnoreCase;

    [TestCase("Тест — вариант 2", "Тест — вариант 10")]
    [TestCase("Урок 2", "Урок 10")]
    [TestCase("7 класс", "11 класс")]
    [TestCase("Тест", "Тест — вариант 2")]
    [TestCase("", "а")]
    [TestCase("Глава 9", "Глава 18446744073709551616")]
    [TestCase("Глава 18446744073709551615", "Глава 18446744073709551616")]
    public void Compare_OrdersNaturally(string smaller, string larger)
    {
        Assert.That(Comparer.Compare(smaller, larger), Is.LessThan(0));
        Assert.That(Comparer.Compare(larger, smaller), Is.GreaterThan(0));
    }

    [TestCase("ДРОБИ — вариант 3", "дроби — вариант 3")]
    [TestCase("Ёлка", "ёлка")]
    public void Compare_IgnoresCase(string left, string right)
    {
        Assert.That(Comparer.Compare(left, right), Is.Zero);
    }

    [Test]
    public void Compare_LeadingZeros_EqualValueThenShorterFirst()
    {
        Assert.That(Comparer.Compare("Урок 007", "Урок 8"), Is.LessThan(0));
        Assert.That(Comparer.Compare("Урок 7", "Урок 007"), Is.LessThan(0));
    }

    [Test]
    public void Compare_NullsSortFirst()
    {
        Assert.That(Comparer.Compare(null, "а"), Is.LessThan(0));
        Assert.That(Comparer.Compare("а", null), Is.GreaterThan(0));
        Assert.That(Comparer.Compare(null, null), Is.Zero);
    }

    [Test]
    public void Sort_MixedTitles_UsesNaturalOrder()
    {
        string[] titles = ["Урок 10", "урок 2", "Урок 1", "Алгебра (8 класс)", "Алгебра (10 класс)"];

        var sorted = titles.Order(Comparer).ToList();

        Assert.That(sorted, Is.EqualTo(["Алгебра (8 класс)", "Алгебра (10 класс)", "Урок 1", "урок 2", "Урок 10"]));
    }
}
