using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Tests.Support;

internal static class CrosswordGeneratorFixtures
{
    public static CrosswordEntry[] ItVocabulary() =>
        Words(
            "ПРОЦЕССОР", "ПАМЯТЬ", "ПРОГРАММА", "МОНИТОР", "МЫШЬ",
            "ФАЙЛ", "СЕТЬ", "КОД", "ДАННЫЕ", "АЛГОРИТМ",
            "ЦИКЛ", "ФУНКЦИЯ", "МАССИВ", "СТРОКА", "ЧИСЛО",
            "БИТ", "БАЙТ", "СЕРВЕР", "КЛИЕНТ", "БАЗА");

    public static CrosswordEntry[] MixedLongVocabulary() =>
        Words(
            "ИНФОРМАТИКА", "ПРОГРАММИСТ", "АЛГОРИТМ", "КОМПЬЮТЕР", "ПРОЦЕССОР",
            "МОНИТОР", "КЛАВИАТУРА", "ОПЕРАЦИЯ", "КОМПИЛЯЦИЯ", "ИНТЕРПРЕТАТОР",
            "ИДЕНТИФИКАТОР", "ИНКАПСУЛЯЦИЯ", "ПОЛИМОРФИЗМ", "НАСЛЕДОВАНИЕ", "РЕКУРСИЯ",
            "МАССИВ", "СТРОКА", "ФУНКЦИЯ", "ПЕРЕМЕННАЯ", "ЦИКЛ",
            "СЕРВЕР", "КЛИЕНТ", "БАЗА", "СЕТЬ", "ФАЙЛ",
            "КРИПТОГРАФИЯ", "ВИРТУАЛИЗАЦИЯ", "СИНХРОНИЗАЦИЯ", "МНОГОПОТОЧНОСТЬ", "АРХИТЕКТУРА");

    public static CrosswordEntry[] DenseShortVocabulary() =>
        Words(
            "КОТ", "ТОК", "ОКО", "КТО", "КОД", "ДОК",
            "ОСА", "СОК", "КОСА", "ТОСТ", "СТОЛ", "ЛОСК",
            "СЛОТ", "ТОЛК", "КЛАСС", "СКАЛА", "ЛАК", "КОЛ",
            "ЛОТ", "СОТ", "ТАК", "КАТ", "АКТ", "ТОКАТ",
            "СКОТ", "МОСТ", "СОМ", "МАК", "КОМ", "ТОМ");

    public static CrosswordEntry[] LongRareVocabulary() =>
        Words(
            "КОТ", "ТОК", "ОКО", "КТО", "КОД", "ДОК",
            "ОСА", "СОК", "КОСА", "ТОСТ", "СТОЛ", "ЛОСК",
            "СЛОТ", "ТОЛК", "ЛАК", "КОЛ", "ЛОТ", "СОТ",
            "ТАК", "КАТ", "АКТ", "СКОТ", "МОСТ", "СОМ",
            "МАК", "КОМ", "ТОМ", "ЭЛЕКТРОНИКА");

    public static CrosswordEntry[] FffPrefixVocabulary() =>
        Words("FFF", "FFF1", "FFF2", "FFF3", "FFF4", "FFF5", "FFF6");

    public static CrosswordEntry[] BridgeVocabulary() =>
    [
        new CrosswordEntry("AAAA", "первое"),
        new CrosswordEntry("BBBB", "второе"),
        new CrosswordEntry("AB", "мост")
    ];

    public static CrosswordEntry[] Words(params string[] answers)
    {
        var entries = new CrosswordEntry[answers.Length];
        for (var index = 0; index < answers.Length; index++)
        {
            entries[index] = new CrosswordEntry(answers[index], $"описание {index + 1}");
        }

        return entries;
    }

    public static int CountCrossings(CrosswordLayout layout)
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
}
