using System.Diagnostics;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain.Crosswords;
using static StepInDev.Quiz.Application.Tests.Support.CrosswordGeneratorFixtures;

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
}
