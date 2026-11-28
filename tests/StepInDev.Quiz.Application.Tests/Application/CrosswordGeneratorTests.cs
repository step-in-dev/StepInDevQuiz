using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Tests.Domain;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class CrosswordGeneratorTests
{
    [Test]
    public void Generate_PlacesCrossingWordsAndReadsThemBack()
    {
        var entries = new[]
        {
            new CrosswordEntry("КОТ", "животное"),
            new CrosswordEntry("ТОК", "электричество"),
            new CrosswordEntry("ОКНО", "в стене")
        };

        var layout = CrosswordGenerator.Generate(entries, new Random(1)).Layout;

        Assert.That(layout.PlacedCount, Is.GreaterThanOrEqualTo(2));
        Assert.That(layout.Rows, Is.LessThanOrEqualTo(CrosswordLimits.MaxGridSize));
        Assert.That(layout.Columns, Is.LessThanOrEqualTo(CrosswordLimits.MaxGridSize));

        foreach (var placement in layout.Across.Concat(layout.Down))
        {
            AssertWordOnGrid(layout, placement);
        }
    }

    [Test]
    public void Generate_SharedPrefixWords_DoesNotLayThemOnOneLine()
    {
        var entries = new[]
        {
            new CrosswordEntry("FFF", "dddd"),
            new CrosswordEntry("FFF1", "dddd"),
            new CrosswordEntry("FFF2", "dddd"),
            new CrosswordEntry("FFF3", "dddd"),
            new CrosswordEntry("FFF4", "dddd"),
            new CrosswordEntry("FFF5", "dddd"),
            new CrosswordEntry("FFF6", "dddd")
        };

        for (var seed = 0; seed < 40; seed++)
        {
            CrosswordGenerationResult generated = null!;
            Assert.DoesNotThrow(() => generated = CrosswordGenerator.Generate(entries, new Random(seed)));
            Assert.That(generated.Layout.PlacedCount, Is.GreaterThan(0), $"seed {seed}");
            foreach (var placement in generated.Layout.Placements)
            {
                AssertWordOnGrid(generated.Layout, placement);
            }
        }
    }

    [Test]
    public void Generate_PlacesWordsWithDigitsAndHyphens()
    {
        var entries = new[]
        {
            new CrosswordEntry("WIFI-6", "стандарт"),
            new CrosswordEntry("I-9", "процессор")
        };

        var generated = CrosswordGenerator.Generate(entries, new Random(4));

        Assert.That(generated.Layout.PlacedCount, Is.EqualTo(2));
        Assert.That(generated.Unplaced, Is.Empty);
        foreach (var placement in generated.Layout.Placements)
        {
            AssertWordOnGrid(generated.Layout, placement);
        }

        Assert.That(generated.Layout.Cells, Does.Contain('-'));
        Assert.That(generated.Layout.Cells, Does.Contain('6'));
        Assert.That(generated.Layout.Cells, Does.Contain('9'));
    }

    [Test]
    public void Generate_DoesNotCreateSideBySideAdjacency()
    {
        var entries = new[]
        {
            new CrosswordEntry("МАМА", "родственница"),
            new CrosswordEntry("ПАПА", "родственник"),
            new CrosswordEntry("РАМА", "для картины")
        };

        var layout = CrosswordGenerator.Generate(entries, new Random(42)).Layout;

        AssertNoSideBySideAdjacency(layout);
    }

    [Test]
    public void Generate_UnconnectedWord_EndsUpUnplaced()
    {
        var entries = new[]
        {
            new CrosswordEntry("КОТ", "животное"),
            new CrosswordEntry("ТОК", "ток"),
            // Same length as the others, no shared letters, sorts between them.
            new CrosswordEntry("МИР", "вселенная")
        };

        var generated = CrosswordGenerator.Generate(entries, new Random(7));

        Assert.That(generated.Unplaced, Does.Contain("МИР"));
        Assert.That(generated.Layout.PlacedCount, Is.EqualTo(2));
    }

    [Test]
    public void Generate_SameSeed_IsDeterministic()
    {
        var entries = new[]
        {
            new CrosswordEntry("ПРОЦЕССОР", "микросхема"),
            new CrosswordEntry("ПАМЯТЬ", "хранение"),
            new CrosswordEntry("ПРОГРАММА", "код"),
            new CrosswordEntry("МОНИТОР", "экран"),
            new CrosswordEntry("МЫШЬ", "устройство")
        };

        var first = CrosswordGenerator.Generate(entries, new Random(99));
        var second = CrosswordGenerator.Generate(entries, new Random(99));

        Assert.That(second.Layout.Rows, Is.EqualTo(first.Layout.Rows));
        Assert.That(second.Layout.Columns, Is.EqualTo(first.Layout.Columns));
        Assert.That(second.Layout.Cells, Is.EqualTo(first.Layout.Cells));
        Assert.That(second.Layout.Across, Is.EqualTo(first.Layout.Across));
        Assert.That(second.Layout.Down, Is.EqualTo(first.Layout.Down));
        Assert.That(second.Unplaced, Is.EqualTo(first.Unplaced));
    }

    [Test]
    public void Generate_EntryOrder_MatchesInputNotGridNumbers()
    {
        var entries = new[]
        {
            new CrosswordEntry("ТОК", "электричество"),
            new CrosswordEntry("КОТ", "животное")
        };

        var layout = CrosswordGenerator.Generate(entries, new Random(3)).Layout;

        Assert.That(layout.PlacedCount, Is.EqualTo(2));
        Assert.That(layout.EntryOrder, Is.EqualTo(SampleLayouts.TokThenKot));
        var acrossThenDown = layout.Across.Select(placement => placement.Answer)
            .Concat(layout.Down.Select(placement => placement.Answer))
            .ToList();
        Assert.That(acrossThenDown, Is.EqualTo(SampleLayouts.KotThenTok));
        Assert.That(acrossThenDown, Is.Not.EqualTo(layout.EntryOrder));
    }

    [Test]
    public void Generate_NumbersStartsInReadingOrder()
    {
        var entries = new[]
        {
            new CrosswordEntry("КОТ", "животное"),
            new CrosswordEntry("ТОК", "ток")
        };

        var layout = CrosswordGenerator.Generate(entries, new Random(3)).Layout;
        var starts = layout.Across.Concat(layout.Down)
            .Select(placement => (placement.Number, placement.Row, placement.Column))
            .Distinct()
            .OrderBy(item => item.Number)
            .ToList();

        for (var index = 1; index < starts.Count; index++)
        {
            var previous = starts[index - 1];
            var current = starts[index];
            Assert.That(current.Number, Is.EqualTo(previous.Number + 1));
            Assert.That(
                current.Row > previous.Row
                || (current.Row == previous.Row && current.Column > previous.Column),
                Is.True);
        }
    }

    [Test]
    public void Generate_StaysWithinMaxGridSize()
    {
        var alphabet = "АБВГДЕЖЗИЙКЛМНОПРСТУФХЦЧШЩЭЮЯ";
        var entries = new List<CrosswordEntry>();
        for (var index = 0; index < 12; index++)
        {
            var length = 4 + (index % 4);
            var answer = new string(alphabet[index], 1)
                + new string(alphabet[(index + 3) % alphabet.Length], length - 1);
            entries.Add(new CrosswordEntry(answer, $"описание {index}"));
        }

        var layout = CrosswordGenerator.Generate(entries, new Random(11)).Layout;

        Assert.That(layout.Rows, Is.LessThanOrEqualTo(CrosswordLimits.MaxGridSize));
        Assert.That(layout.Columns, Is.LessThanOrEqualTo(CrosswordLimits.MaxGridSize));
    }

    private static void AssertWordOnGrid(CrosswordLayout layout, CrosswordPlacement placement)
    {
        for (var index = 0; index < placement.Answer.Length; index++)
        {
            var row = placement.Direction == CrosswordDirection.Across
                ? placement.Row
                : placement.Row + index;
            var column = placement.Direction == CrosswordDirection.Across
                ? placement.Column + index
                : placement.Column;
            Assert.That(layout.GetCell(row, column), Is.EqualTo(placement.Answer[index]));
        }
    }

    private static void AssertNoSideBySideAdjacency(CrosswordLayout layout)
    {
        for (var row = 0; row < layout.Rows; row++)
        {
            for (var column = 0; column < layout.Columns; column++)
            {
                if (layout.GetCell(row, column) is null)
                {
                    continue;
                }

                var hasRight = column + 1 < layout.Columns && layout.GetCell(row, column + 1) is not null;
                var hasDown = row + 1 < layout.Rows && layout.GetCell(row + 1, column) is not null;
                if (hasRight)
                {
                    Assert.That(
                        IsCoveredByPlacement(layout, row, column, CrosswordDirection.Across),
                        Is.True,
                        $"Adjacent letters at ({row},{column})-({row},{column + 1}) are not part of an across word.");
                }

                if (hasDown)
                {
                    Assert.That(
                        IsCoveredByPlacement(layout, row, column, CrosswordDirection.Down),
                        Is.True,
                        $"Adjacent letters at ({row},{column})-({row + 1},{column}) are not part of a down word.");
                }
            }
        }
    }

    private static bool IsCoveredByPlacement(
        CrosswordLayout layout,
        int row,
        int column,
        CrosswordDirection direction)
    {
        var placements = direction == CrosswordDirection.Across ? layout.Across : layout.Down;
        foreach (var placement in placements)
        {
            for (var index = 0; index < placement.Answer.Length - 1; index++)
            {
                var r = direction == CrosswordDirection.Across ? placement.Row : placement.Row + index;
                var c = direction == CrosswordDirection.Across ? placement.Column + index : placement.Column;
                if (r == row && c == column)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
