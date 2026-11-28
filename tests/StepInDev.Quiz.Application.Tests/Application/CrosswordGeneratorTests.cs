using System.Diagnostics;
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

    [Test]
    public void Generate_ClosedLoop_HasMoreCrossingsThanSpanningTree()
    {
        var entries = new[]
        {
            new CrosswordEntry("КОД", "программа"),
            new CrosswordEntry("КОТ", "животное"),
            new CrosswordEntry("ДАК", "птица"),
            new CrosswordEntry("ТАК", "утверждение")
        };

        var generated = CrosswordGenerator.Generate(entries, new Random(1));
        var layout = generated.Layout;

        Assert.That(generated.Unplaced, Is.Empty);
        Assert.That(layout.PlacedCount, Is.EqualTo(4));
        Assert.That(CountCrossings(layout), Is.GreaterThan(layout.PlacedCount - 1));
        AssertConnected(layout);
        AssertNoSideBySideAdjacency(layout);
        foreach (var placement in layout.Placements)
        {
            AssertWordOnGrid(layout, placement);
        }
    }

    [Test]
    public void Generate_BridgeWord_PlacesAllRegardlessOfInputOrder()
    {
        var aaaa = new CrosswordEntry("AAAA", "первое");
        var bbbb = new CrosswordEntry("BBBB", "второе");
        var ab = new CrosswordEntry("AB", "мост");
        var orders = new[]
        {
            new[] { aaaa, bbbb, ab },
            new[] { aaaa, ab, bbbb },
            new[] { bbbb, aaaa, ab },
            new[] { bbbb, ab, aaaa },
            new[] { ab, aaaa, bbbb },
            new[] { ab, bbbb, aaaa }
        };

        for (var seed = 0; seed < 8; seed++)
        {
            foreach (var entries in orders)
            {
                var generated = CrosswordGenerator.Generate(entries, new Random(seed));
                Assert.That(generated.Unplaced, Is.Empty, $"seed {seed} order {entries[0].Answer},{entries[1].Answer},{entries[2].Answer}");
                Assert.That(generated.Layout.PlacedCount, Is.EqualTo(3), $"seed {seed}");
                AssertConnected(generated.Layout);
                AssertNoSideBySideAdjacency(generated.Layout);
            }
        }
    }

    [Test]
    public void Generate_MultipleSeeds_PreservesInvariants()
    {
        var itWords = Words(
            "ПРОЦЕССОР", "ПАМЯТЬ", "ПРОГРАММА", "МОНИТОР", "МЫШЬ",
            "ФАЙЛ", "СЕТЬ", "КОД", "ДАННЫЕ", "АЛГОРИТМ",
            "ЦИКЛ", "ФУНКЦИЯ", "МАССИВ", "СТРОКА", "ЧИСЛО",
            "БИТ", "БАЙТ", "СЕРВЕР", "КЛИЕНТ", "БАЗА");
        var denseWords = Words(
            "КОТ", "ТОК", "ОКО", "КТО", "КОД", "ДОК",
            "ОСА", "СОК", "КОСА", "ТОСТ", "СТОЛ", "ЛОСК",
            "СЛОТ", "ТОЛК", "КЛАСС", "СКАЛА", "ЛАК", "КОЛ",
            "ЛОТ", "СОТ", "ТАК", "КАТ", "АКТ", "ТОКАТ",
            "СКОТ", "МОСТ", "СОМ", "МАК", "КОМ", "ТОМ");

        AssertInvariantsAcrossSeeds(itWords, seedCount: 25, requireCycle: false);
        AssertInvariantsAcrossSeeds(denseWords, seedCount: 25, requireCycle: true);
    }

    [Test]
    public void Generate_DenseWordList_FindsMultipleExtraCrossings()
    {
        var entries = Words(
            "КОТ", "ТОК", "ОКО", "КТО", "КОД", "ДОК",
            "ОСА", "СОК", "КОСА", "ТОСТ", "СТОЛ", "ЛОСК",
            "СЛОТ", "ТОЛК", "КЛАСС", "СКАЛА", "ЛАК", "КОЛ",
            "ЛОТ", "СОТ", "ТАК", "КАТ", "АКТ", "ТОКАТ",
            "СКОТ", "МОСТ", "СОМ", "МАК", "КОМ", "ТОМ");

        var extras = new int[20];
        for (var seed = 0; seed < extras.Length; seed++)
        {
            var generated = CrosswordGenerator.Generate(entries, new Random(seed));
            var layout = generated.Layout;
            Assert.That(layout.PlacedCount, Is.EqualTo(entries.Length), $"seed {seed}");
            Assert.That(generated.Unplaced, Is.Empty, $"seed {seed}");
            var extra = CountCrossings(layout) - (layout.PlacedCount - 1);
            extras[seed] = extra;
            Assert.That(extra, Is.GreaterThan(0), $"seed {seed} should form at least one cycle");
            AssertConnected(layout);
            AssertNoSideBySideAdjacency(layout);
        }

        Assert.That(extras.Average(), Is.GreaterThanOrEqualTo(3.0));
    }

    [Test]
    public void Generate_ItVocabulary_FindsExtraCrossings()
    {
        var entries = ItVocabulary();
        var extras = new int[20];
        for (var seed = 0; seed < extras.Length; seed++)
        {
            var generated = CrosswordGenerator.Generate(entries, new Random(seed));
            var layout = generated.Layout;
            Assert.That(layout.PlacedCount, Is.EqualTo(entries.Length), $"seed {seed}");
            Assert.That(generated.Unplaced, Is.Empty, $"seed {seed}");
            var extra = CountCrossings(layout) - (layout.PlacedCount - 1);
            extras[seed] = extra;
            Assert.That(extra, Is.GreaterThan(0), $"seed {seed} should form at least one cycle");
            AssertConnected(layout);
            AssertNoSideBySideAdjacency(layout);
        }

        Assert.That(extras.Average(), Is.GreaterThanOrEqualTo(2.0));
    }

    [Test]
    public void Generate_MixedLongWordList_PlacesMostWordsWithExtraCrossings()
    {
        var entries = MixedLongVocabulary();
        var placed = new int[20];
        var extras = new int[20];
        for (var seed = 0; seed < placed.Length; seed++)
        {
            var generated = CrosswordGenerator.Generate(entries, new Random(seed));
            var layout = generated.Layout;
            Assert.That(layout.Rows, Is.LessThanOrEqualTo(CrosswordLimits.MaxGridSize), $"seed {seed}");
            Assert.That(layout.Columns, Is.LessThanOrEqualTo(CrosswordLimits.MaxGridSize), $"seed {seed}");
            AssertConnected(layout);
            AssertNoSideBySideAdjacency(layout);
            foreach (var placement in layout.Placements)
            {
                AssertWordOnGrid(layout, placement);
            }

            placed[seed] = layout.PlacedCount;
            extras[seed] = CountCrossings(layout) - Math.Max(0, layout.PlacedCount - 1);
            Assert.That(placed[seed], Is.GreaterThanOrEqualTo(23), $"seed {seed} placed {placed[seed]}");
            Assert.That(generated.Unplaced.Count, Is.EqualTo(entries.Length - placed[seed]), $"seed {seed}");
            if (layout.PlacedCount >= 4)
            {
                Assert.That(extras[seed], Is.GreaterThan(0), $"seed {seed} should form at least one cycle");
            }
        }

        Assert.That(placed.Average(), Is.GreaterThanOrEqualTo(24.5));
        Assert.That(extras.Average(), Is.GreaterThanOrEqualTo(7.0));
    }

    [Test]
    public void Generate_LongRareWordAmongShortWords_PlacesTheLongWord()
    {
        var entries = Words(
            "КОТ", "ТОК", "ОКО", "КТО", "КОД", "ДОК",
            "ОСА", "СОК", "КОСА", "ТОСТ", "СТОЛ", "ЛОСК",
            "СЛОТ", "ТОЛК", "ЛАК", "КОЛ", "ЛОТ", "СОТ",
            "ТАК", "КАТ", "АКТ", "СКОТ", "МОСТ", "СОМ",
            "МАК", "КОМ", "ТОМ", "ЭЛЕКТРОНИКА");

        for (var seed = 0; seed < 20; seed++)
        {
            var generated = CrosswordGenerator.Generate(entries, new Random(seed));
            Assert.That(generated.Unplaced, Is.Empty, $"seed {seed}");
            Assert.That(generated.Layout.PlacedCount, Is.EqualTo(entries.Length), $"seed {seed}");
            Assert.That(
                generated.Layout.Placements.Any(placement => placement.Answer == "ЭЛЕКТРОНИКА"),
                Is.True,
                $"seed {seed}");
            AssertConnected(generated.Layout);
            AssertNoSideBySideAdjacency(generated.Layout);
        }
    }

    [Test]
    public void Generate_ThirtyMixedWords_CompletesPromptly()
    {
        var entries = MixedLongVocabulary();
        var worstMs = 0.0;
        for (var seed = 0; seed < 8; seed++)
        {
            var stopwatch = Stopwatch.StartNew();
            var generated = CrosswordGenerator.Generate(entries, new Random(seed));
            stopwatch.Stop();
            worstMs = Math.Max(worstMs, stopwatch.Elapsed.TotalMilliseconds);
            Assert.That(generated.Layout.PlacedCount, Is.GreaterThan(0), $"seed {seed}");
        }

        Assert.That(worstMs, Is.LessThan(2000), $"slowest seed took {worstMs:F0} ms");
    }

    private static CrosswordEntry[] ItVocabulary() =>
        Words(
            "ПРОЦЕССОР", "ПАМЯТЬ", "ПРОГРАММА", "МОНИТОР", "МЫШЬ",
            "ФАЙЛ", "СЕТЬ", "КОД", "ДАННЫЕ", "АЛГОРИТМ",
            "ЦИКЛ", "ФУНКЦИЯ", "МАССИВ", "СТРОКА", "ЧИСЛО",
            "БИТ", "БАЙТ", "СЕРВЕР", "КЛИЕНТ", "БАЗА");

    private static CrosswordEntry[] MixedLongVocabulary() =>
        Words(
            "ИНФОРМАТИКА", "ПРОГРАММИСТ", "АЛГОРИТМ", "КОМПЬЮТЕР", "ПРОЦЕССОР",
            "МОНИТОР", "КЛАВИАТУРА", "ОПЕРАЦИЯ", "КОМПИЛЯЦИЯ", "ИНТЕРПРЕТАТОР",
            "ИДЕНТИФИКАТОР", "ИНКАПСУЛЯЦИЯ", "ПОЛИМОРФИЗМ", "НАСЛЕДОВАНИЕ", "РЕКУРСИЯ",
            "МАССИВ", "СТРОКА", "ФУНКЦИЯ", "ПЕРЕМЕННАЯ", "ЦИКЛ",
            "СЕРВЕР", "КЛИЕНТ", "БАЗА", "СЕТЬ", "ФАЙЛ",
            "КРИПТОГРАФИЯ", "ВИРТУАЛИЗАЦИЯ", "СИНХРОНИЗАЦИЯ", "МНОГОПОТОЧНОСТЬ", "АРХИТЕКТУРА");

    private static CrosswordEntry[] Words(params string[] answers)
    {
        var entries = new CrosswordEntry[answers.Length];
        for (var index = 0; index < answers.Length; index++)
        {
            entries[index] = new CrosswordEntry(answers[index], $"описание {index + 1}");
        }

        return entries;
    }

    private static void AssertInvariantsAcrossSeeds(
        IReadOnlyList<CrosswordEntry> entries,
        int seedCount,
        bool requireCycle)
    {
        for (var seed = 0; seed < seedCount; seed++)
        {
            CrosswordGenerationResult generated = null!;
            Assert.DoesNotThrow(() => generated = CrosswordGenerator.Generate(entries, new Random(seed)));
            var layout = generated.Layout;
            Assert.That(layout.PlacedCount, Is.GreaterThan(0), $"seed {seed}");
            Assert.That(layout.Rows, Is.LessThanOrEqualTo(CrosswordLimits.MaxGridSize), $"seed {seed}");
            Assert.That(layout.Columns, Is.LessThanOrEqualTo(CrosswordLimits.MaxGridSize), $"seed {seed}");
            AssertConnected(layout);
            AssertNoSideBySideAdjacency(layout);
            foreach (var placement in layout.Placements)
            {
                AssertWordOnGrid(layout, placement);
            }

            if (requireCycle && layout.PlacedCount >= 4)
            {
                Assert.That(
                    CountCrossings(layout),
                    Is.GreaterThan(layout.PlacedCount - 1),
                    $"seed {seed} should form at least one cycle");
            }
        }
    }

    private static int CountCrossings(CrosswordLayout layout)
    {
        var crossings = 0;
        for (var row = 0; row < layout.Rows; row++)
        {
            for (var column = 0; column < layout.Columns; column++)
            {
                if (layout.GetCell(row, column) is null)
                {
                    continue;
                }

                if (IsCellCovered(layout, row, column, CrosswordDirection.Across)
                    && IsCellCovered(layout, row, column, CrosswordDirection.Down))
                {
                    crossings++;
                }
            }
        }

        return crossings;
    }

    private static bool IsCellCovered(
        CrosswordLayout layout,
        int row,
        int column,
        CrosswordDirection direction)
    {
        var placements = direction == CrosswordDirection.Across ? layout.Across : layout.Down;
        foreach (var placement in placements)
        {
            for (var index = 0; index < placement.Answer.Length; index++)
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

    private static void AssertConnected(CrosswordLayout layout)
    {
        if (layout.PlacedCount <= 1)
        {
            return;
        }

        var placements = layout.Placements;
        var visited = new bool[placements.Count];
        var queue = new Queue<int>();
        queue.Enqueue(0);
        visited[0] = true;
        var seen = 0;
        while (queue.Count > 0)
        {
            var index = queue.Dequeue();
            seen++;
            for (var other = 0; other < placements.Count; other++)
            {
                if (visited[other] || !SharesCell(placements[index], placements[other]))
                {
                    continue;
                }

                visited[other] = true;
                queue.Enqueue(other);
            }
        }

        Assert.That(seen, Is.EqualTo(placements.Count), "Placed words must form a single connected component.");
    }

    private static bool SharesCell(CrosswordPlacement left, CrosswordPlacement right)
    {
        for (var leftIndex = 0; leftIndex < left.Answer.Length; leftIndex++)
        {
            var leftCell = CellOf(left, leftIndex);
            for (var rightIndex = 0; rightIndex < right.Answer.Length; rightIndex++)
            {
                if (leftCell == CellOf(right, rightIndex))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static (int Row, int Column) CellOf(CrosswordPlacement placement, int index) =>
        placement.Direction == CrosswordDirection.Across
            ? (placement.Row, placement.Column + index)
            : (placement.Row + index, placement.Column);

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
