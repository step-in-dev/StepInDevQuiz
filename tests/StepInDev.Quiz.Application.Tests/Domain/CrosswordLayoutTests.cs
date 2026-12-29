using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Domain;

[TestFixture]
public sealed class CrosswordLayoutTests
{
    private static readonly string[] ExpectedHedgehog = ["ЁЖИК"];

    private static readonly string[] MessyEntryOrder = [null!, "", "  ", "ТОК", "ток", "КОТ"];

    [Test]
    public void FromPlacements_SingleAcrossWord_FillsCells()
    {
        var layout = SampleLayouts.Cat();

        Assert.That(layout.Rows, Is.EqualTo(1));
        Assert.That(layout.Columns, Is.EqualTo(3));
        Assert.That(layout.Across, Has.Count.EqualTo(1));
        Assert.That(layout.Down, Is.Empty);
        Assert.That(layout.GetCell(0, 0), Is.EqualTo('К'));
        Assert.That(layout.GetCell(0, 1), Is.EqualTo('О'));
        Assert.That(layout.GetCell(0, 2), Is.EqualTo('Т'));
    }

    [Test]
    public void FromPlacements_CrossingWords_ShareLetter()
    {
        var layout = SampleLayouts.CatAndCurrent();

        Assert.That(layout.PlacedCount, Is.EqualTo(2));
        Assert.That(layout.GetCell(0, 2), Is.EqualTo('Т'));
        Assert.That(layout.GetCell(1, 2), Is.EqualTo('О'));
        Assert.That(layout.GetCell(2, 2), Is.EqualTo('К'));
        Assert.That(layout.Across[0].Number, Is.EqualTo(1));
        Assert.That(layout.Down[0].Number, Is.EqualTo(2));
    }

    [Test]
    public void FromPlacements_EmptyGridWithoutWords_IsAllowed()
    {
        var layout = CrosswordLayout.FromPlacements(0, 0, []);

        Assert.That(layout.Rows, Is.EqualTo(0));
        Assert.That(layout.Columns, Is.EqualTo(0));
        Assert.That(layout.PlacedCount, Is.EqualTo(0));
        Assert.That(layout.EntryOrder, Is.Empty);
    }

    [Test]
    public void FromPlacements_GridTooLarge_Throws()
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                CrosswordLimits.MaxGridSize + 1,
                3,
                [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное")]));

        Assert.That(ex!.Message, Is.EqualTo($"Размер сетки — от 1 до {CrosswordLimits.MaxGridSize}."));
    }

    [Test]
    public void FromPlacements_TooManyWords_Throws()
    {
        var placements = Enumerable.Range(0, CrosswordLimits.MaxWords + 1)
            .Select(index => new CrosswordPlacement(
                index + 1,
                0,
                0,
                CrosswordDirection.Across,
                "КОТ",
                "животное"))
            .ToList();

        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(3, 3, placements));

        Assert.That(ex!.Message, Is.EqualTo($"Слишком много слов — максимум {CrosswordLimits.MaxWords}."));
    }

    [Test]
    public void FromPlacements_DigitsAndHyphen_FillCells()
    {
        var layout = CrosswordLayout.FromPlacements(
            1,
            6,
            [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "WIFI-6", "стандарт")]);

        Assert.That(layout.GetCell(0, 0), Is.EqualTo('W'));
        Assert.That(layout.GetCell(0, 4), Is.EqualTo('-'));
        Assert.That(layout.GetCell(0, 5), Is.EqualTo('6'));
    }

    [Test]
    public void FromPlacements_OtherPunctuation_Throws()
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                1,
                4,
                [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ!", "животное")]));

        Assert.That(
            ex!.Message,
            Is.EqualTo("Слово «КОТ!» может содержать только буквы, цифры, дефис и апостроф."));
    }

    [Test]
    public void FromPlacements_WordTooShort_Throws()
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                1,
                1,
                [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "Я", "местоимение")]));

        Assert.That(
            ex!.Message,
            Is.EqualTo($"Слово «Я» слишком короткое — минимум {CrosswordLimits.MinWordLength} буквы."));
    }

    [Test]
    public void FromPlacements_WordTooLong_Throws()
    {
        var answer = new string('А', CrosswordLimits.MaxWordLength + 1);
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                1,
                answer.Length,
                [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, answer, "длинное")]));

        Assert.That(
            ex!.Message,
            Is.EqualTo($"Слово «{answer}» слишком длинное — максимум {CrosswordLimits.MaxWordLength} букв."));
    }

    [Test]
    public void FromPlacements_EmptyClue_Throws()
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                1,
                3,
                [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "  ")]));

        Assert.That(ex!.Message, Is.EqualTo("У слова «КОТ» пустое описание."));
    }

    [Test]
    public void FromPlacements_WordOutsideGrid_Throws()
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                1,
                2,
                [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное")]));

        Assert.That(ex!.Message, Is.EqualTo("Слово «КОТ» выходит за пределы сетки."));
    }

    [Test]
    public void FromPlacements_CrossingLettersDisagree_Throws()
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                3,
                3,
                [
                    new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное"),
                    new CrosswordPlacement(1, 0, 2, CrosswordDirection.Down, "МИР", "вселенная")
                ]));

        Assert.That(
            ex!.Message,
            Is.EqualTo("На пересечении не совпадают буквы (строка 1, столбец 3)."));
    }

    [Test]
    public void FromPlacements_SameNumberOnDifferentStarts_Throws()
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                3,
                3,
                [
                    new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное"),
                    new CrosswordPlacement(1, 0, 2, CrosswordDirection.Down, "ТОК", "электричество")
                ]));

        Assert.That(ex!.Message, Is.EqualTo("Номер 1 используется в разных клетках."));
    }

    [Test]
    public void FromPlacements_TwoNumbersOnSameStart_Throws()
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                3,
                3,
                [
                    new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное"),
                    new CrosswordPlacement(2, 0, 0, CrosswordDirection.Down, "КИТ", "море")
                ]));

        Assert.That(ex!.Message, Is.EqualTo("У одной начальной клетки несколько номеров."));
    }

    [Test]
    public void FromPlacements_DuplicateAnswers_Throws()
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                2,
                3,
                [
                    new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное"),
                    new CrosswordPlacement(2, 1, 0, CrosswordDirection.Across, "кот", "ещё раз")
                ]));

        Assert.That(ex!.Message, Is.EqualTo("Слово «КОТ» уже указано."));
    }

    [Test]
    public void HasSameAnswers_IgnoresOrderAndNormalizes()
    {
        var layout = SampleLayouts.CatAndCurrent();

        Assert.That(
            layout.HasSameAnswers(
            [
                new CrosswordEntry("ток", "электричество"),
                new CrosswordEntry("кот", "животное")
            ]),
            Is.True);
        Assert.That(
            layout.HasSameAnswers([new CrosswordEntry("КОТ", "животное")]),
            Is.False);
        Assert.That(
            layout.HasSameAnswers(
            [
                new CrosswordEntry("КОТ", "животное"),
                new CrosswordEntry("МИР", "вселенная")
            ]),
            Is.False);
    }

    [Test]
    public void ContainsAnswers_AllowsExtraWords()
    {
        var layout = SampleLayouts.CatAndCurrent();

        Assert.That(
            layout.ContainsAnswers(
            [
                new CrosswordEntry("КОТ", "животное"),
                new CrosswordEntry("ТОК", "электричество"),
                new CrosswordEntry("МИР", "вселенная")
            ]),
            Is.True);
        Assert.That(
            layout.ContainsAnswers([new CrosswordEntry("КОТ", "животное")]),
            Is.False);
    }

    [Test]
    public void FromPlacements_WithoutEntryOrder_UsesAcrossThenDown()
    {
        var layout = SampleLayouts.CatAndCurrent();

        Assert.That(layout.EntryOrder, Is.EqualTo(SampleLayouts.KotThenTok));
    }

    [Test]
    public void FromPlacements_KeepsSuppliedEntryOrderAndNormalizes()
    {
        var layout = SampleLayouts.CatAndCurrent(["ток", "кот"]);

        Assert.That(layout.EntryOrder, Is.EqualTo(SampleLayouts.TokThenKot));
        Assert.That(layout.Across[0].Answer, Is.EqualTo("КОТ"));
        Assert.That(layout.Down[0].Answer, Is.EqualTo("ТОК"));
    }

    [Test]
    public void FromPlacements_Apostrophe_FillsCell()
    {
        var layout = CrosswordLayout.FromPlacements(
            1,
            9,
            [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КАМП’ЮТАР", "прылада")]);

        Assert.That(layout.GetCell(0, 4), Is.EqualTo('\''));
        Assert.That(layout.Across[0].Answer, Is.EqualTo("КАМП'ЮТАР"));
    }

    [TestCase("ЧАТ-БОТ", 3, "ВЕБ-САЙТ", 3)]
    [TestCase("КАМП'ЮТАР", 2, "АБ'ЁМ", 4)]
    public void FromPlacements_CrossingOnFixedSeparator_Throws(string across, int row, string down, int column)
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                10,
                10,
                [
                    new CrosswordPlacement(1, row, 0, CrosswordDirection.Across, across, "первое"),
                    new CrosswordPlacement(2, 0, column, CrosswordDirection.Down, down, "второе")
                ]));

        Assert.That(
            ex!.Message,
            Is.EqualTo($"Слова не могут пересекаться на дефисе или апострофе (строка {row + 1}, столбец {column + 1})."));
    }

    [TestCase("--")]
    [TestCase("''")]
    public void FromPlacements_SeparatorOnly_Throws(string answer)
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                1,
                2,
                [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, answer, "разделитель")]));

        Assert.That(
            ex!.Message,
            Is.EqualTo($"Слово «{answer}» должно содержать хотя бы одну букву или цифру."));
    }

    [Test]
    public void FromPlacements_PreservesYoInEntryOrder()
    {
        var layout = CrosswordLayout.FromPlacements(
            1,
            4,
            [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "ЁЖИК", "зверь")],
            ["ёжик"]);

        Assert.That(layout.EntryOrder, Is.EqualTo(ExpectedHedgehog));
    }

    [Test]
    public void FromPlacements_PartialEntryOrder_AppendsAcrossThenDown()
    {
        var layout = SampleLayouts.CatAndCurrent(["ТОК", "МИР"]);

        Assert.That(layout.EntryOrder, Is.EqualTo(SampleLayouts.TokThenKot));
    }

    [Test]
    public void FromPlacements_SkipsNullEmptyAndDuplicateEntryOrderItems()
    {
        var layout = SampleLayouts.CatAndCurrent(MessyEntryOrder);

        Assert.That(layout.EntryOrder, Is.EqualTo(SampleLayouts.TokThenKot));
    }

    [Test]
    public void WithClues_KeepsGeometryAndReplacesClues()
    {
        var layout = SampleLayouts.CatAndCurrent();

        var updated = layout.WithClues(
        [
            new CrosswordEntry("ТОК", "движение зарядов"),
            new CrosswordEntry("КОТ", "домашнее животное")
        ]);

        Assert.That(updated.Rows, Is.EqualTo(layout.Rows));
        Assert.That(updated.Columns, Is.EqualTo(layout.Columns));
        Assert.That(updated.GetCell(0, 0), Is.EqualTo('К'));
        Assert.That(updated.Across[0].Clue, Is.EqualTo("домашнее животное"));
        Assert.That(updated.Down[0].Clue, Is.EqualTo("движение зарядов"));
        Assert.That(updated.Across[0].Number, Is.EqualTo(1));
        Assert.That(updated.Down[0].Number, Is.EqualTo(2));
        Assert.That(updated.EntryOrder, Is.EqualTo(SampleLayouts.TokThenKot));
    }

    [Test]
    public void WithClues_DifferentAnswers_Throws()
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            SampleLayouts.Cat().WithClues([new CrosswordEntry("ТОК", "электричество")]));

        Assert.That(ex!.Message, Is.EqualTo("Список слов не совпадает с сеткой."));
    }

    [Test]
    public void FromPlacements_WordNotBounded_Throws()
    {
        var ex = Assert.Throws<InvalidCrosswordException>(() =>
            CrosswordLayout.FromPlacements(
                1,
                6,
                [
                    new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное"),
                    new CrosswordPlacement(2, 0, 3, CrosswordDirection.Across, "ТОК", "электричество")
                ]));

        Assert.That(ex!.Message, Is.EqualTo("Слово «КОТ» не заканчивается на границе."));
    }
}

internal static class SampleLayouts
{
    public static readonly string[] KotThenTok = ["КОТ", "ТОК"];

    public static readonly string[] TokThenKot = ["ТОК", "КОТ"];

    public static CrosswordLayout Cat() =>
        CrosswordLayout.FromPlacements(
            1,
            3,
            [new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное")]);

    public static CrosswordLayout CatAndCurrent(IReadOnlyList<string>? entryOrder = null) =>
        CrosswordLayout.FromPlacements(
            3,
            3,
            [
                new CrosswordPlacement(1, 0, 0, CrosswordDirection.Across, "КОТ", "животное"),
                new CrosswordPlacement(2, 0, 2, CrosswordDirection.Down, "ТОК", "электричество")
            ],
            entryOrder);
}
