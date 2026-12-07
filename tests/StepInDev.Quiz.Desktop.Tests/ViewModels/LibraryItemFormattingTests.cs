using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
[SetCulture("ru-RU")]
public sealed class LibraryItemFormattingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Created = new(2026, 10, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Updated = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Taken = new(2026, 10, 12, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void FormatShortDate_SameYear_OmitsYearAndAbbreviationDot()
    {
        Assert.That(LibraryItemFormatting.FormatShortDate(Taken, Now), Is.EqualTo("12 окт"));
    }

    [Test]
    public void FormatShortDate_OtherYear_AddsYear()
    {
        Assert.That(LibraryItemFormatting.FormatShortDate(Taken.AddYears(-1), Now), Is.EqualTo("12 окт 2025"));
    }

    [Test]
    public void FormatQuizSubtitle_ControlWithoutAttempts_ShowsUpdatedDateAndQuestions()
    {
        var subtitle = LibraryItemFormatting.FormatQuizSubtitle(QuizMode.Control, Updated, null, 10, 0, Now);

        Assert.That(subtitle, Is.EqualTo("обнов. 10 окт · 10 вопр."));
    }

    [Test]
    public void FormatQuizSubtitle_ControlWithAttempts_PrefersLastAttemptDate()
    {
        var subtitle = LibraryItemFormatting.FormatQuizSubtitle(QuizMode.Control, Updated, Taken, 10, 18, Now);

        Assert.That(subtitle, Is.EqualTo("пров. 12 окт · 10 вопр. · 18 попыток"));
    }

    [Test]
    public void FormatQuizSubtitle_Practice_PrefixesModeAndOmitsAttempts()
    {
        var subtitle = LibraryItemFormatting.FormatQuizSubtitle(QuizMode.Practice, Updated, null, 5, 3, Now);

        Assert.That(subtitle, Is.EqualTo("Практика · обнов. 10 окт · 5 вопр."));
    }

    [Test]
    public void FormatQuizToolTip_Control_ListsTitleModeDatesAndCode()
    {
        var tip = LibraryItemFormatting.FormatQuizToolTip(
            "Циклы — вариант 2", QuizMode.Control, Created, Updated, Taken, 10, 1, "K7M2P4");

        Assert.That(tip.Split('\n'), Is.EqualTo(new[]
        {
            "Циклы — вариант 2",
            "Режим: Контроль · 10 вопросов · 1 попытка",
            $"Проведён: {Full(Taken)}",
            $"Изменён: {Full(Updated)} · Создан: {Full(Created)}",
            "Код: K7M2P4"
        }));
    }

    [Test]
    public void FormatQuizToolTip_PracticeWithoutAttempts_OmitsAttemptsAndTakenLine()
    {
        var tip = LibraryItemFormatting.FormatQuizToolTip(
            "Дроби", QuizMode.Practice, null, Updated, null, 2, 0, string.Empty);

        Assert.That(tip.Split('\n'), Is.EqualTo(new[]
        {
            "Дроби",
            "Режим: Практика · 2 вопроса",
            $"Изменён: {Full(Updated)}"
        }));
    }

    [Test]
    public void FormatCrosswordToolTip_ListsTitleDatesAndCode()
    {
        var tip = LibraryItemFormatting.FormatCrosswordToolTip("Животные", Created, Updated, "CRS234");

        Assert.That(tip.Split('\n'), Is.EqualTo(new[]
        {
            "Животные",
            $"Изменён: {Full(Updated)} · Создан: {Full(Created)}",
            "Код: CRS234"
        }));
        Assert.That(LibraryItemFormatting.FormatCrosswordSubtitle(Updated, Now), Is.EqualTo("обнов. 10 окт"));
    }

    [TestCase(1, "1 попытка")]
    [TestCase(3, "3 попытки")]
    [TestCase(5, "5 попыток")]
    [TestCase(11, "11 попыток")]
    [TestCase(21, "21 попытка")]
    [TestCase(112, "112 попыток")]
    public void FormatQuizSubtitle_PluralizesAttempts(int count, string expected)
    {
        var subtitle = LibraryItemFormatting.FormatQuizSubtitle(QuizMode.Control, Updated, Taken, 1, count, Now);

        Assert.That(subtitle, Does.EndWith(" · " + expected));
    }

    private static string Full(DateTimeOffset value) => LibraryItemFormatting.FormatFullDateTime(value);
}
