using System.Globalization;
using System.Text;

namespace StepInDev.Quiz.Application.Crosswords;

public static class CrosswordInputParser
{
    // Longer separators first. Trailing-space variants are optional so
    // "слово —" / "слово\t" still split and surface «пустое описание».
    private static readonly string[] Separators =
    [
        " — ",
        " – ",
        " - ",
        " —",
        " –",
        " -",
        "\t"
    ];

    public sealed record ParseResult(
        IReadOnlyList<CrosswordEntry> Entries,
        IReadOnlyList<string> Errors);

    public static ParseResult Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var entries = new List<CrosswordEntry>();
        var errors = new List<string>();
        var seenAnswers = new HashSet<string>(StringComparer.Ordinal);
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');

        for (var index = 0; index < lines.Length; index++)
        {
            var lineNumber = index + 1;
            var rawLine = lines[index];
            // TrimStart only: TrimEnd would swallow a trailing tab / dash separator
            // and turn "кот\t" / "кот —" into a false «нет описания» format error.
            var line = rawLine.TrimStart();
            if (line.TrimEnd().Length == 0)
            {
                continue;
            }

            if (!TrySplit(line, out var rawAnswer, out var rawClue))
            {
                errors.Add(
                    $"Строка {lineNumber}: нет описания — используйте формат «слово — описание».");
                continue;
            }

            var answer = NormalizeAnswer(rawAnswer);
            var clue = NormalizeClue(rawClue);

            if (answer.Length == 0)
            {
                errors.Add($"Строка {lineNumber}: пустое слово.");
                continue;
            }

            if (answer.Contains(' ', StringComparison.Ordinal))
            {
                errors.Add(
                    $"Строка {lineNumber}: ответ должен быть одним словом без пробелов.");
                continue;
            }

            if (!IsLettersOnly(answer))
            {
                errors.Add(
                    $"Строка {lineNumber}: слово может содержать только буквы.");
                continue;
            }

            if (answer.Length < CrosswordLimits.MinWordLength)
            {
                errors.Add(
                    $"Строка {lineNumber}: слово слишком короткое — минимум {CrosswordLimits.MinWordLength} буквы.");
                continue;
            }

            if (answer.Length > CrosswordLimits.MaxWordLength)
            {
                errors.Add(
                    $"Строка {lineNumber}: слово слишком длинное — максимум {CrosswordLimits.MaxWordLength} букв.");
                continue;
            }

            if (clue.Length == 0)
            {
                errors.Add($"Строка {lineNumber}: пустое описание.");
                continue;
            }

            if (clue.Length > CrosswordLimits.MaxClueLength)
            {
                errors.Add(
                    $"Строка {lineNumber}: описание слишком длинное — максимум {CrosswordLimits.MaxClueLength} символов.");
                continue;
            }

            if (!seenAnswers.Add(answer))
            {
                errors.Add($"Строка {lineNumber}: слово «{answer}» уже указано.");
                continue;
            }

            entries.Add(new CrosswordEntry(answer, clue));
        }

        if (entries.Count > CrosswordLimits.MaxWords)
        {
            errors.Add(
                $"Слишком много слов — максимум {CrosswordLimits.MaxWords}.");
        }

        if (entries.Count == 0 && errors.Count == 0)
        {
            errors.Add("Введите хотя бы одно слово в формате «слово — описание».");
        }

        return new ParseResult(entries, errors);
    }

    private static bool TrySplit(string line, out string answer, out string clue)
    {
        foreach (var separator in Separators)
        {
            var index = line.IndexOf(separator, StringComparison.Ordinal);
            if (index < 0)
            {
                continue;
            }

            answer = line[..index];
            clue = line[(index + separator.Length)..];
            return true;
        }

        answer = string.Empty;
        clue = string.Empty;
        return false;
    }

    internal static string NormalizeAnswer(string raw)
    {
        var upper = raw.Trim().ToUpper(CultureInfo.GetCultureInfo("ru-RU"));
        return upper.Replace('Ё', 'Е').Replace('ё', 'Е');
    }

    internal static string NormalizeClue(string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(trimmed.Length);
        foreach (var ch in trimmed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.Format)
            {
                continue;
            }

            builder.Append(ch);
        }

        return builder.ToString().Trim();
    }

    private static bool IsLettersOnly(string text) => text.All(char.IsLetter);
}
