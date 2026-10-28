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
}
