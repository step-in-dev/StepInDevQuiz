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

        var layoutIssue = LayoutIssue(text.Body, text.Language);
        if (layoutIssue is not null)
        {
            issues.Add(layoutIssue);
        }

        return new TypingReadinessResult(issues.Count == 0, issues);
    }

    public static string? LayoutIssue(string? body, TypingLanguage language)
    {
        var untypable = TypingTextNormalizer.FindOffLayoutChars(body, language);
        if (untypable.Count == 0)
        {
            return null;
        }

        var listed = FormatChars(untypable);
        if (!TypingTextNormalizer.CanImproveByNormalize(body, language))
        {
            return $"В тексте есть символы, которых нет на клавиатуре: {listed}. Уберите их или смените язык текста.";
        }

        var remaining = TypingTextNormalizer.FindOffLayoutChars(
            TypingTextNormalizer.NormalizeForKeyboard(body, language),
            language);
        if (remaining.Count == 0)
        {
            return $"В тексте есть символы, которых нет на клавиатуре: {listed}. Нажмите «Нормализовать для клавиатуры».";
        }

        return $"В тексте есть символы, которых нет на клавиатуре: {listed}. Нажмите «Нормализовать для клавиатуры», затем уберите оставшиеся символы или смените язык текста.";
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
