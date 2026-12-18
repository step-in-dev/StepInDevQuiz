using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class QuizVariantTitleTests
{
    [Test]
    public void Next_FirstVariant_UsesNumberTwo()
    {
        Assert.That(
            QuizVariantTitle.Next("Дроби", ["Дроби", "Другой тест"]),
            Is.EqualTo("Дроби — вариант 2"));
    }

    [Test]
    public void Next_SkipsExistingNumbers()
    {
        Assert.That(
            QuizVariantTitle.Next(
                "Дроби",
                ["Дроби", "Дроби — вариант 2", "Дроби — вариант 4", "Другой — вариант 3"]),
            Is.EqualTo("Дроби — вариант 3"));
    }

    [Test]
    public void Next_FromExistingVariant_DoesNotStackSuffix()
    {
        Assert.That(
            QuizVariantTitle.Next(
                "Дроби — вариант 2",
                ["Дроби", "Дроби — вариант 2"]),
            Is.EqualTo("Дроби — вариант 3"));
    }

    [Test]
    public void Next_EmptyTitle_UsesFallbackBase()
    {
        Assert.That(
            QuizVariantTitle.Next("  ", []),
            Is.EqualTo("Без названия — вариант 2"));
    }

    [Test]
    public void BaseTitle_StripsVariantSuffix()
    {
        Assert.That(QuizVariantTitle.BaseTitle("Дроби — вариант 2"), Is.EqualTo("Дроби"));
        Assert.That(QuizVariantTitle.BaseTitle("Дроби"), Is.EqualTo("Дроби"));
    }

    [TestCase("Дроби — вариант 2", "Дроби", 2)]
    [TestCase("  Циклы (8 класс) — вариант 10  ", "Циклы (8 класс)", 10)]
    public void TryParseVariant_SplitsBaseAndNumber(string title, string expectedBase, int expectedNumber)
    {
        Assert.That(QuizVariantTitle.TryParseVariant(title, out var baseTitle, out var number), Is.True);
        Assert.That(baseTitle, Is.EqualTo(expectedBase));
        Assert.That(number, Is.EqualTo(expectedNumber));
    }

    [TestCase("Дроби — вариант 1")]
    [TestCase("Дроби — вариант 0")]
    [TestCase("Дроби")]
    [TestCase(" — вариант 2")]
    [TestCase("Дроби - вариант 2")]
    [TestCase("")]
    public void TryParseVariant_RejectsNonVariants(string title)
    {
        Assert.That(QuizVariantTitle.TryParseVariant(title, out var baseTitle, out var number), Is.False);
        Assert.That(baseTitle, Is.Empty);
        Assert.That(number, Is.Zero);
    }
}
