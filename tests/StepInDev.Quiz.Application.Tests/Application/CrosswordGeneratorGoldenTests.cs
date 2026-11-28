using System.Security.Cryptography;
using System.Text;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Application;

[TestFixture]
public sealed class CrosswordGeneratorGoldenTests
{
    private const string ItHash = "164E63327460170E63A6EB5898293B6146CE33D2422F0CCFA5D86BB98ED6A079";
    private const string MixedLongHash = "AB69B25AE25783ED9A8585EA96F1D92938733267C0253F43C032B7F3BD81A9E3";
    private const string DenseShortHash = "AA63602CB42924FB2A4147E0D991A756E88B54BD904F194E377E7751317CC08A";
    private const string LongRareHash = "31A13C6EDAAFA538D0F7FD03146A2A0B52B5B420B04A49F711AF354E61ADF252";
    private const string FffPrefixHash = "0BE430BCB6B60450103D8A75FADB08EAC06870103063CE57145BDBB959AD0F51";
    private const string BridgeHash = "EBD5CC793A8B2B86AA26F387F1D858E20B692185FE059EE81558375CB2EB9DCD";

    [Test]
    public void Generate_GoldenHashes_MatchCapturedLayouts()
    {
        var cases = new (string Name, string Expected, CrosswordEntry[] Entries)[]
        {
            ("it", ItHash, ItVocabulary()),
            ("mixed-long", MixedLongHash, MixedLongVocabulary()),
            ("dense-short", DenseShortHash, DenseShortVocabulary()),
            ("long-rare", LongRareHash, LongRareVocabulary()),
            ("fff-prefix", FffPrefixHash, FffPrefixVocabulary()),
            ("bridge", BridgeHash, BridgeVocabulary())
        };

        var mismatches = new List<string>();
        foreach (var (name, expected, entries) in cases)
        {
            var actual = HashLayouts(entries);
            if (!string.Equals(actual, expected, StringComparison.Ordinal))
            {
                mismatches.Add($"{name}: expected {expected}, actual {actual}");
            }
        }

        Assert.That(mismatches, Is.Empty, string.Join('\n', mismatches));
    }

    private static string HashLayouts(IReadOnlyList<CrosswordEntry> entries)
    {
        var builder = new StringBuilder();
        for (var seed = 0; seed < 50; seed++)
        {
            var generated = CrosswordGenerator.Generate(entries, new Random(seed));
            AppendFingerprint(builder, generated);
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    private static void AppendFingerprint(StringBuilder builder, CrosswordGenerationResult generated)
    {
        var layout = generated.Layout;
        builder.Append(layout.Rows).Append('\t').Append(layout.Columns).Append('\n');
        foreach (var cell in layout.Cells)
        {
            builder.Append(cell ?? '.');
        }

        builder.Append('\n');
        foreach (var placement in layout.Across)
        {
            builder.Append("A\t")
                .Append(placement.Number).Append('\t')
                .Append(placement.Row).Append('\t')
                .Append(placement.Column).Append('\t')
                .Append(placement.Answer).Append('\n');
        }

        foreach (var placement in layout.Down)
        {
            builder.Append("D\t")
                .Append(placement.Number).Append('\t')
                .Append(placement.Row).Append('\t')
                .Append(placement.Column).Append('\t')
                .Append(placement.Answer).Append('\n');
        }

        builder.Append("U\t");
        builder.AppendJoin('\t', generated.Unplaced);
        builder.Append('\n');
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
