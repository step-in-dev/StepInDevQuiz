using System.Diagnostics;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class CrosswordGeneratorBenchmark
{
    private const int SeedCount = 200;

    [Test]
    [Explicit]
    public void Benchmark_PrintsMeansAndSlowestRun()
    {
        var cases = new (string Name, CrosswordEntry[] Entries)[]
        {
            ("it", ItVocabulary()),
            ("mixed-long", MixedLongVocabulary()),
            ("dense-short", DenseShortVocabulary()),
            ("long-rare", LongRareVocabulary()),
            ("fff-prefix", FffPrefixVocabulary()),
            ("bridge", BridgeVocabulary())
        };

        var lines = new List<string>
        {
            $"{"list",-12} {"placed",10} {"extra",10} {"area",10} {"slowest_ms",12}"
        };
        foreach (var (name, entries) in cases)
        {
            var row = Measure(entries);
            lines.Add(
                $"{name,-12} {row.Placed,10:F3} {row.Extra,10:F3} {row.Area,10:F3} {row.SlowestMs,12:F1}");
        }

        var report = string.Join('\n', lines);
        TestContext.Out.WriteLine(report);
        Console.WriteLine(report);
        Assert.Pass(report);
    }

    private static (double Placed, double Extra, double Area, double SlowestMs) Measure(
        IReadOnlyList<CrosswordEntry> entries)
    {
        var placedSum = 0.0;
        var extraSum = 0.0;
        var areaSum = 0.0;
        var slowestMs = 0.0;
        for (var seed = 0; seed < SeedCount; seed++)
        {
            var stopwatch = Stopwatch.StartNew();
            var generated = CrosswordGenerator.Generate(entries, new Random(seed));
            stopwatch.Stop();
            slowestMs = Math.Max(slowestMs, stopwatch.Elapsed.TotalMilliseconds);
            var layout = generated.Layout;
            var placed = layout.PlacedCount;
            placedSum += placed;
            extraSum += CountCrossings(layout) - Math.Max(0, placed - 1);
            areaSum += layout.Rows * layout.Columns;
        }

        return (placedSum / SeedCount, extraSum / SeedCount, areaSum / SeedCount, slowestMs);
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

    private static CrosswordEntry[] DenseShortVocabulary() =>
        Words(
            "КОТ", "ТОК", "ОКО", "КТО", "КОД", "ДОК",
            "ОСА", "СОК", "КОСА", "ТОСТ", "СТОЛ", "ЛОСК",
            "СЛОТ", "ТОЛК", "КЛАСС", "СКАЛА", "ЛАК", "КОЛ",
            "ЛОТ", "СОТ", "ТАК", "КАТ", "АКТ", "ТОКАТ",
            "СКОТ", "МОСТ", "СОМ", "МАК", "КОМ", "ТОМ");

    private static CrosswordEntry[] LongRareVocabulary() =>
        Words(
            "КОТ", "ТОК", "ОКО", "КТО", "КОД", "ДОК",
            "ОСА", "СОК", "КОСА", "ТОСТ", "СТОЛ", "ЛОСК",
            "СЛОТ", "ТОЛК", "ЛАК", "КОЛ", "ЛОТ", "СОТ",
            "ТАК", "КАТ", "АКТ", "СКОТ", "МОСТ", "СОМ",
            "МАК", "КОМ", "ТОМ", "ЭЛЕКТРОНИКА");

    private static CrosswordEntry[] FffPrefixVocabulary() =>
        Words("FFF", "FFF1", "FFF2", "FFF3", "FFF4", "FFF5", "FFF6");

    private static CrosswordEntry[] BridgeVocabulary() =>
    [
        new CrosswordEntry("AAAA", "первое"),
        new CrosswordEntry("BBBB", "второе"),
        new CrosswordEntry("AB", "мост")
    ];

    private static CrosswordEntry[] Words(params string[] answers)
    {
        var entries = new CrosswordEntry[answers.Length];
        for (var index = 0; index < answers.Length; index++)
        {
            entries[index] = new CrosswordEntry(answers[index], $"описание {index + 1}");
        }

        return entries;
    }
}
