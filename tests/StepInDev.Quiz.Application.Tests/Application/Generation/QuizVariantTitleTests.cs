using System.Text;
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

    [TestCase("How many times does the loop run?")]
    [TestCase("Колькі разоў выканаецца цыкл?")]
    public void Next_EmptyTitle_IgnoresSampleTexts(string sample)
    {
        Assert.That(
            QuizVariantTitle.Next("  ", [], [sample]),
            Is.EqualTo("Без названия — вариант 2"));
    }

    [Test]
    public void Next_EmptyTitle_ReusesSiblingSuffix()
    {
        Assert.That(
            QuizVariantTitle.Next("  ", ["Без названия — варыянт 2"]),
            Is.EqualTo("Без названия — варыянт 3"));
    }

    [Test]
    public void Next_BelarusianTitle_UsesBelarusianSuffix()
    {
        Assert.That(
            QuizVariantTitle.Next("1. Першыя крокі і рэдагаванне кода", []),
            Is.EqualTo("1. Першыя крокі і рэдагаванне кода — варыянт 2"));
    }

    [Test]
    public void Next_AmbiguousBelarusianTitle_UsesSampleTexts()
    {
        Assert.That(
            QuizVariantTitle.Next(
                "8. Цыкл for",
                [],
                ["Выканана праграма. Колькі разоў выканаецца цыкл?"]),
            Is.EqualTo("8. Цыкл for — варыянт 2"));
    }

    [Test]
    public void Next_RussianCodeHeavyQuiz_KeepsRussianSuffix()
    {
        const string prompt =
            "Что выведет программа?\n```python\nfor i in range(10):\n    print(i * 2)\nprint('done')\n```";
        Assert.That(
            QuizVariantTitle.Next("1. Python", [], [prompt]),
            Is.EqualTo("1. Python — вариант 2"));
    }

    [Test]
    public void Next_EnglishQuiz_UsesEnglishSuffix()
    {
        Assert.That(
            QuizVariantTitle.Next("Python Loops", [], ["How many times does the loop run?"]),
            Is.EqualTo("Python Loops — variant 2"));
    }

    [Test]
    public void Next_FromBelarusianVariant_DoesNotStackSuffix()
    {
        Assert.That(
            QuizVariantTitle.Next(
                "8. Цыкл for — варыянт 2",
                ["8. Цыкл for", "8. Цыкл for — варыянт 2"]),
            Is.EqualTo("8. Цыкл for — варыянт 3"));
    }

    [Test]
    public void Next_ReusesSiblingBelarusianSuffix()
    {
        Assert.That(
            QuizVariantTitle.Next(
                "8. Цыкл for",
                ["8. Цыкл for", "8. Цыкл for — варыянт 2"]),
            Is.EqualTo("8. Цыкл for — варыянт 3"));
    }

    [Test]
    public void Next_CaseInsensitiveBaseCollision_SkipsExistingNumber()
    {
        Assert.That(
            QuizVariantTitle.Next("дроби", ["Дроби — вариант 2"]),
            Is.EqualTo("дроби — вариант 3"));
    }

    [Test]
    public void Next_MixedCaseBelarusianSuffix_NormalizesWord()
    {
        Assert.That(
            QuizVariantTitle.Next("6. Функцыі — Варыянт 2", ["6. Функцыі — Варыянт 2"]),
            Is.EqualTo("6. Функцыі — варыянт 3"));
    }

    [Test]
    public void Next_FromNumberOneBelarusianSuffix_KeepsBelarusianWord()
    {
        Assert.That(
            QuizVariantTitle.Next("8. Цыкл for — варыянт 1", []),
            Is.EqualTo("8. Цыкл for — варыянт 2"));
    }

    [Test]
    public void Next_NonLetterTitle_FallsBackToRussianSuffix()
    {
        Assert.That(
            QuizVariantTitle.Next("123", []),
            Is.EqualTo("123 — вариант 2"));
    }

    [TestCase("і и и", "і и и — вариант 2")]
    [TestCase("і и", "і и — варыянт 2")]
    [TestCase("і ў и", "і ў и — варыянт 2")]
    public void Next_MixedExclusiveLetters_PrefersBelarusianOnTieOrMajority(
        string title,
        string expected)
    {
        Assert.That(QuizVariantTitle.Next(title, []), Is.EqualTo(expected));
    }

    [Test]
    public void Next_NfdBelarusianTitle_KeepsBelarusianSuffix()
    {
        var title = "Быў жоўты колер".Normalize(NormalizationForm.FormD);
        Assert.That(QuizVariantTitle.Next(title, []), Is.EqualTo(title + " — варыянт 2"));
    }

    [Test]
    public void BaseTitle_StripsVariantSuffix()
    {
        Assert.That(QuizVariantTitle.BaseTitle("Дроби — вариант 2"), Is.EqualTo("Дроби"));
        Assert.That(QuizVariantTitle.BaseTitle("Дроби"), Is.EqualTo("Дроби"));
        Assert.That(QuizVariantTitle.BaseTitle("Дроби — вариант 1"), Is.EqualTo("Дроби"));
        Assert.That(
            QuizVariantTitle.BaseTitle("1. Першыя крокі і рэдагаванне кода — варыянт 2"),
            Is.EqualTo("1. Першыя крокі і рэдагаванне кода"));
        Assert.That(QuizVariantTitle.BaseTitle("Loops — variant 2"), Is.EqualTo("Loops"));
        Assert.That(QuizVariantTitle.BaseTitle("Дроби — вариант ٢"), Is.EqualTo("Дроби — вариант ٢"));
    }

    [TestCase("Дроби — вариант 2", "Дроби", 2)]
    [TestCase("  Циклы (8 класс) — вариант 10  ", "Циклы (8 класс)", 10)]
    [TestCase("1. Першыя крокі і рэдагаванне кода — варыянт 2", "1. Першыя крокі і рэдагаванне кода", 2)]
    [TestCase("8. Цыкл for — варыянт 10", "8. Цыкл for", 10)]
    [TestCase("6. Функцыі — Варыянт 2", "6. Функцыі", 2)]
    [TestCase("Loops — variant 2", "Loops", 2)]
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
    [TestCase("6. Функцыі — варыянт 1")]
    [TestCase("6. Функцыі — варыянт 0")]
    [TestCase("6. Функцыі - варыянт 2")]
    [TestCase(" — варыянт 2")]
    [TestCase("Loops — variant 1")]
    [TestCase("Дроби — вариант ٢")]
    public void TryParseVariant_RejectsNonVariants(string title)
    {
        Assert.That(QuizVariantTitle.TryParseVariant(title, out var baseTitle, out var number), Is.False);
        Assert.That(baseTitle, Is.Empty);
        Assert.That(number, Is.Zero);
    }
}
