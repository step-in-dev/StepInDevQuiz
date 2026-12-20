namespace StepInDev.Quiz.Domain.Typing;

public sealed record TypingReadinessResult(bool IsReady, IReadOnlyList<string> Issues);

public static class TypingReadiness
{
    public static TypingReadinessResult Check(TypingText text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var issues = new List<string>();
        var normalized = TypingTextNormalizer.NormalizeForKeyboard(text.Body, text.Language);
        if (normalized.Length < TypingLimits.MinBodyLength)
        {
            issues.Add("Текст должен содержать минимум 10 символов.");
        }

        var untypable = TypingTextNormalizer.FindOffLayoutChars(text.Body, text.Language);
        if (untypable.Count > 0)
        {
            issues.Add(
                $"В тексте есть символы, которых нет на клавиатуре: {FormatChars(untypable)}. Нажмите «Нормализовать для клавиатуры».");
        }

        return new TypingReadinessResult(issues.Count == 0, issues);
    }

    private static string FormatChars(IReadOnlyList<char> chars)
    {
        var shown = chars.Take(6).Select(FormatChar);
        return string.Join(", ", shown);
    }

    private static string FormatChar(char ch) => ch switch
    {
        '\n' or '\r' => "перенос строки",
        '\t' => "табуляция",
        _ => ch.ToString()
    };
}
