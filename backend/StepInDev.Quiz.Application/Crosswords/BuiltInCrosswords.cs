using System.Text.Json;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Crosswords;

namespace StepInDev.Quiz.Application.Crosswords;

public sealed class BuiltInCrosswords : IBuiltInCrosswords
{
    public static IReadOnlyList<int> GradeOrder { get; } = [6, 7, 8];

    private readonly Lazy<Catalog> _catalog = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);

    public IReadOnlyList<BuiltInCrossword> All => _catalog.Value.Items;

    public static string GradeLabel(int grade) => $"{grade} класс";

    public bool TryGetById(string id, out BuiltInCrossword crossword)
    {
        if (!string.IsNullOrWhiteSpace(id) && _catalog.Value.ById.TryGetValue(id, out var found))
        {
            crossword = found;
            return true;
        }

        crossword = null!;
        return false;
    }

    public bool TryGetByCode(string code, out BuiltInCrossword crossword)
    {
        var normalized = JoinCode.TryNormalizeBuiltInCode(code);
        if (normalized is not null && _catalog.Value.ByCode.TryGetValue(normalized, out var found))
        {
            crossword = found;
            return true;
        }

        crossword = null!;
        return false;
    }

    public bool IsCodeTaken(string code) => TryGetByCode(code, out _);

    private static Catalog Load()
    {
        var items = new List<BuiltInCrossword>(24);
        foreach (var grade in GradeOrder)
        {
            items.AddRange(LoadGrade(grade));
        }

        return new Catalog(items);
    }

    private static List<BuiltInCrossword> LoadGrade(int grade)
    {
        var resourceName = $"StepInDev.Quiz.Application.Crosswords.BuiltIn.grade{grade}.json";
        var assembly = typeof(BuiltInCrosswords).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Не найден встроенный набор кроссвордов для {grade} класса.");
        var stored = JsonSerializer.Deserialize(stream, BuiltInCrosswordsJsonContext.Default.ListBuiltInCrosswordStorage)
            ?? throw new InvalidOperationException($"Не удалось прочитать встроенные кроссворды для {grade} класса.");

        var result = new List<BuiltInCrossword>(stored.Count);
        foreach (var item in stored)
        {
            var code = JoinCode.TryNormalizeBuiltInCode(item.Code)
                ?? throw new InvalidOperationException($"Некорректный код у кроссворда «{item.Id}».");
            var layout = CrosswordLayout.FromPlacements(item.Rows, item.Columns, item.Placements);
            result.Add(new BuiltInCrossword(item.Id, code, grade, item.Title, item.Source, layout));
        }

        return result;
    }

    private sealed class Catalog
    {
        public Catalog(IReadOnlyList<BuiltInCrossword> items)
        {
            Items = items;
            ById = items.ToDictionary(item => item.Id, StringComparer.Ordinal);
            ByCode = items.ToDictionary(item => item.Code, StringComparer.Ordinal);
        }

        public IReadOnlyList<BuiltInCrossword> Items { get; }

        public Dictionary<string, BuiltInCrossword> ById { get; }

        public Dictionary<string, BuiltInCrossword> ByCode { get; }
    }
}
