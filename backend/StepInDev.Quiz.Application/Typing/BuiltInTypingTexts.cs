using System.Text.Json;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public sealed class BuiltInTypingTexts : IBuiltInTypingTexts
{
    private readonly Lazy<Catalog> _catalog = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);

    public IReadOnlyList<BuiltInTypingText> All => _catalog.Value.Items;

    public IReadOnlyList<BuiltInTypingText> ByLanguage(TypingLanguage language) =>
        _catalog.Value.Items.Where(item => item.Language == language).ToList();

    public bool TryGetById(string id, out BuiltInTypingText text)
    {
        if (!string.IsNullOrWhiteSpace(id) && _catalog.Value.ById.TryGetValue(id, out var found))
        {
            text = found;
            return true;
        }

        text = null!;
        return false;
    }

    public bool TryGetByCode(string code, out BuiltInTypingText text)
    {
        var normalized = JoinCode.TryNormalizeBuiltInCode(code);
        if (normalized is not null && _catalog.Value.ByCode.TryGetValue(normalized, out var found))
        {
            text = found;
            return true;
        }

        text = null!;
        return false;
    }

    public bool IsCodeTaken(string code)
    {
        var normalized = JoinCode.TryNormalizeBuiltInCode(code);
        return normalized is not null && _catalog.Value.ByCode.ContainsKey(normalized);
    }

    private static Catalog Load()
    {
        var items = new List<BuiltInTypingText>(95);
        items.AddRange(LoadLanguage(TypingLanguage.Ru, "ru"));
        items.AddRange(LoadLanguage(TypingLanguage.En, "en"));
        items.AddRange(LoadLanguage(TypingLanguage.Be, "be"));
        return new Catalog(items);
    }

    private static List<BuiltInTypingText> LoadLanguage(TypingLanguage language, string suffix)
    {
        var resourceName = $"StepInDev.Quiz.Application.Typing.BuiltIn.{suffix}.json";
        var assembly = typeof(BuiltInTypingTexts).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Не найден встроенный набор текстов «{suffix}».");
        var stored = JsonSerializer.Deserialize(stream, BuiltInTypingTextsJsonContext.Default.ListBuiltInTypingTextStorage)
            ?? throw new InvalidOperationException($"Не удалось прочитать встроенные тексты «{suffix}».");

        var result = new List<BuiltInTypingText>(stored.Count);
        foreach (var item in stored)
        {
            if (!TypingCopy.TryParseCategory(item.Category, out var category))
            {
                throw new InvalidOperationException($"Некорректная категория у текста «{item.Id}».");
            }

            var code = JoinCode.TryNormalizeBuiltInCode(item.Code)
                ?? throw new InvalidOperationException($"Некорректный код у текста «{item.Id}».");
            result.Add(new BuiltInTypingText(item.Id, code, item.Title, language, category, item.Body));
        }

        return result;
    }

    private sealed class Catalog
    {
        public Catalog(IReadOnlyList<BuiltInTypingText> items)
        {
            Items = items;
            ById = items.ToDictionary(item => item.Id, StringComparer.Ordinal);
            ByCode = items.ToDictionary(item => item.Code, StringComparer.Ordinal);
        }

        public IReadOnlyList<BuiltInTypingText> Items { get; }

        public Dictionary<string, BuiltInTypingText> ById { get; }

        public Dictionary<string, BuiltInTypingText> ByCode { get; }
    }
}
