using StepInDev.Quiz.Domain.Typing;

namespace StepInDev.Quiz.Application.Typing;

public static class TypingCopy
{
    public const string CustomSectionKey = "custom";
    public const string CustomSectionTitle = "От учителя";

    public static IReadOnlyList<TypingLanguage> LanguageOrder { get; } =
    [
        TypingLanguage.Ru,
        TypingLanguage.En,
        TypingLanguage.Be
    ];

    public static IReadOnlyList<TypingCategory> CategoryOrder { get; } =
    [
        TypingCategory.TouchTyping,
        TypingCategory.Warmup,
        TypingCategory.General,
        TypingCategory.Informatics,
        TypingCategory.Hard
    ];

    public static string CategoryLabel(TypingCategory category) => category switch
    {
        TypingCategory.TouchTyping => "Десять пальцев",
        TypingCategory.Warmup => "Разминка",
        TypingCategory.General => "Тексты",
        TypingCategory.Informatics => "Информатика",
        TypingCategory.Hard => "Сложные",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null)
    };

    public static string LanguageCode(TypingLanguage language) => language switch
    {
        TypingLanguage.En => "en",
        TypingLanguage.Be => "be",
        _ => "ru"
    };

    public static string CategoryCode(TypingCategory category) => category switch
    {
        TypingCategory.TouchTyping => "touch_typing",
        TypingCategory.Warmup => "warmup",
        TypingCategory.General => "general",
        TypingCategory.Informatics => "informatics",
        TypingCategory.Hard => "hard",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null)
    };

    public static bool TryParseLanguage(string? value, out TypingLanguage language)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "ru":
                language = TypingLanguage.Ru;
                return true;
            case "en":
                language = TypingLanguage.En;
                return true;
            case "be":
                language = TypingLanguage.Be;
                return true;
            default:
                language = TypingLanguage.Ru;
                return false;
        }
    }

    public static bool TryParseCategory(string? value, out TypingCategory category)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "touch_typing":
            case "touchtyping":
                category = TypingCategory.TouchTyping;
                return true;
            case "warmup":
                category = TypingCategory.Warmup;
                return true;
            case "general":
                category = TypingCategory.General;
                return true;
            case "informatics":
                category = TypingCategory.Informatics;
                return true;
            case "hard":
                category = TypingCategory.Hard;
                return true;
            default:
                category = TypingCategory.Warmup;
                return false;
        }
    }
}
