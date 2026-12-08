using StepInDev.Quiz.Desktop.ViewModels;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
[SetCulture("ru-RU")]
public sealed class LibraryItemFormattingTests
{
    private static readonly DateTimeOffset Created = new(2026, 10, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Updated = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Taken = new(2026, 10, 12, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void FormatQuizToolTip_WithLastAttempt_ListsTitleTakenAndDates()
    {
        var tip = LibraryItemFormatting.FormatQuizToolTip(
            "Циклы — вариант 2", Created, Updated, Taken);

        Assert.That(tip.Split('\n'), Is.EqualTo(new[]
        {
            "Циклы — вариант 2",
            $"Проведён: {Full(Taken)}",
            $"Изменён: {Full(Updated)}",
            $"Создан: {Full(Created)}"
        }));
    }

    [Test]
    public void FormatQuizToolTip_WithoutLastAttempt_OmitsTakenLine()
    {
        var tip = LibraryItemFormatting.FormatQuizToolTip("Дроби", null, Updated, null);

        Assert.That(tip.Split('\n'), Is.EqualTo(new[]
        {
            "Дроби",
            $"Изменён: {Full(Updated)}"
        }));
    }

    [Test]
    public void FormatCrosswordToolTip_ListsTitleAndDates()
    {
        var tip = LibraryItemFormatting.FormatCrosswordToolTip("Животные", Created, Updated);

        Assert.That(tip.Split('\n'), Is.EqualTo(new[]
        {
            "Животные",
            $"Изменён: {Full(Updated)}",
            $"Создан: {Full(Created)}"
        }));
    }

    [Test]
    public void FormatQuizToolTip_WithFolderName_InsertsFolderLineAfterTitle()
    {
        var tip = LibraryItemFormatting.FormatQuizToolTip(
            "Треугольники", Created, Updated, Taken, "Геометрия");

        Assert.That(tip.Split('\n'), Is.EqualTo(new[]
        {
            "Треугольники",
            "Папка: Геометрия",
            $"Проведён: {Full(Taken)}",
            $"Изменён: {Full(Updated)}",
            $"Создан: {Full(Created)}"
        }));
    }

    [Test]
    public void FormatQuizToolTip_WithEmptyFolderName_OmitsFolderLine()
    {
        var tip = LibraryItemFormatting.FormatQuizToolTip("Дроби", null, Updated, null, "  ");

        Assert.That(tip.Split('\n'), Is.EqualTo(new[]
        {
            "Дроби",
            $"Изменён: {Full(Updated)}"
        }));
    }

    [Test]
    public void FormatCrosswordToolTip_WithFolderName_InsertsFolderLineAfterTitle()
    {
        var tip = LibraryItemFormatting.FormatCrosswordToolTip("Животные", Created, Updated, "Биология");

        Assert.That(tip.Split('\n'), Is.EqualTo(new[]
        {
            "Животные",
            "Папка: Биология",
            $"Изменён: {Full(Updated)}",
            $"Создан: {Full(Created)}"
        }));
    }

    private static string Full(DateTimeOffset value) => LibraryItemFormatting.FormatFullDateTime(value);
}
