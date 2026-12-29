using StepInDev.Quiz.Domain.Crosswords;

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

    public sealed record ClueFillInspection(
        IReadOnlyList<CrosswordEntry> FilledEntries,
        IReadOnlyList<string> WordsNeedingClue,
        IReadOnlyList<string> Errors);

    public static ParseResult Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var entries = new List<CrosswordEntry>();
        var errors = new List<string>();
        var seenAnswers = new HashSet<string>(StringComparer.Ordinal);
        var lines = SplitLines(text);

        for (var index = 0; index < lines.Length; index++)
        {
            var lineNumber = index + 1;
            if (!TryReadContentLine(lines[index], out var line))
            {
                continue;
            }

            if (!TrySplit(line, out var rawAnswer, out var rawClue))
            {
                errors.Add(
                    $"Строка {lineNumber}: нет описания — используйте формат «слово — описание».");
                continue;
            }

            var clue = CrosswordText.NormalizeClue(rawClue);
            if (!TryValidateAnswer(rawAnswer, lineNumber, seenAnswers, errors, out var answer))
            {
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

    public static bool HasWordsWithoutClue(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        foreach (var rawLine in SplitLines(text))
        {
            if (!TryReadContentLine(rawLine, out var line))
            {
                continue;
            }

            if (!TrySplit(line, out _, out var rawClue)
                || CrosswordText.NormalizeClue(rawClue).Length == 0)
            {
                return true;
            }
        }

        return false;
    }

    public static ClueFillInspection InspectForClueFill(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var filled = new List<CrosswordEntry>();
        var needing = new List<string>();
        var errors = new List<string>();
        var seenAnswers = new HashSet<string>(StringComparer.Ordinal);
        var lines = SplitLines(text);

        for (var index = 0; index < lines.Length; index++)
        {
            var lineNumber = index + 1;
            if (!TryReadContentLine(lines[index], out var line))
            {
                continue;
            }

            var hasSeparator = TrySplit(line, out var rawAnswer, out var rawClue);
            if (!hasSeparator)
            {
                rawAnswer = line;
            }

            var clue = hasSeparator ? CrosswordText.NormalizeClue(rawClue) : string.Empty;
            var needsClue = !hasSeparator || clue.Length == 0;
            if (!TryValidateAnswer(rawAnswer, lineNumber, seenAnswers, errors, out var answer))
            {
                continue;
            }

            if (needsClue)
            {
                needing.Add(answer);
                continue;
            }

            if (clue.Length > CrosswordLimits.MaxClueLength)
            {
                errors.Add(
                    $"Строка {lineNumber}: описание слишком длинное — максимум {CrosswordLimits.MaxClueLength} символов.");
                continue;
            }

            filled.Add(new CrosswordEntry(answer, clue));
        }

        if (filled.Count + needing.Count > CrosswordLimits.MaxWords)
        {
            errors.Add($"Слишком много слов — максимум {CrosswordLimits.MaxWords}.");
        }

        return new ClueFillInspection(filled, needing, errors);
    }

    public static string FormatEntries(IReadOnlyList<CrosswordEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return string.Join(Environment.NewLine, entries.Select(FormatEntry));
    }

    public static string FormatLayout(CrosswordLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var byAnswer = new Dictionary<string, CrosswordPlacement>(StringComparer.Ordinal);
        foreach (var placement in layout.Placements)
        {
            byAnswer[placement.Answer] = placement;
        }

        var entries = new List<CrosswordEntry>(layout.EntryOrder.Count);
        foreach (var answer in layout.EntryOrder)
        {
            if (!byAnswer.TryGetValue(answer, out var placement))
            {
                continue;
            }

            entries.Add(new CrosswordEntry(placement.Answer, placement.Clue));
        }

        return FormatEntries(entries);
    }

    public static string FormatEntry(CrosswordEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return $"{entry.Answer} — {entry.Clue}";
    }

    public static string MergeGeneratedClues(
        string text,
        IReadOnlyList<CrosswordEntry> generatedClues)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(generatedClues);

        var clues = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in generatedClues)
        {
            clues[entry.Answer] = entry.Clue;
        }

        var lines = SplitLines(text);
        var rewritten = new string[lines.Length];
        for (var index = 0; index < lines.Length; index++)
        {
            var rawLine = lines[index];
            if (!TryReadContentLine(rawLine, out var line))
            {
                rewritten[index] = rawLine;
                continue;
            }

            var hasSeparator = TrySplit(line, out var rawAnswer, out var rawClue);
            var existingClue = hasSeparator ? CrosswordText.NormalizeClue(rawClue) : string.Empty;
            if (hasSeparator && existingClue.Length > 0)
            {
                rewritten[index] = rawLine;
                continue;
            }

            if (!hasSeparator)
            {
                rawAnswer = line;
            }

            var answer = CrosswordText.NormalizeAnswer(rawAnswer);
            rewritten[index] = clues.TryGetValue(answer, out var clue)
                ? FormatEntry(new CrosswordEntry(answer, clue))
                : rawLine;
        }

        return string.Join('\n', rewritten);
    }

    private static string[] SplitLines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');

    private static bool TryReadContentLine(string rawLine, out string line)
    {
        // TrimStart only: TrimEnd would swallow a trailing tab / dash separator
        // and turn "кот\t" / "кот —" into a false «нет описания» format error.
        line = rawLine.TrimStart();
        return line.TrimEnd().Length > 0;
    }

    private static bool TryValidateAnswer(
        string rawAnswer,
        int lineNumber,
        HashSet<string> seenAnswers,
        List<string> errors,
        out string answer)
    {
        answer = CrosswordText.NormalizeAnswer(rawAnswer);
        if (answer.Length == 0)
        {
            errors.Add($"Строка {lineNumber}: пустое слово.");
            return false;
        }

        if (answer.Contains(' ', StringComparison.Ordinal))
        {
            errors.Add($"Строка {lineNumber}: ответ должен быть одним словом без пробелов.");
            return false;
        }

        if (!answer.All(CrosswordText.IsAllowedAnswerChar))
        {
            errors.Add($"Строка {lineNumber}: слово может содержать только буквы, цифры, дефис и апостроф.");
            return false;
        }

        if (!answer.Any(CrosswordText.IsEditableAnswerChar))
        {
            errors.Add($"Строка {lineNumber}: слово должно содержать хотя бы одну букву или цифру.");
            return false;
        }

        if (answer.Length < CrosswordLimits.MinWordLength)
        {
            errors.Add(
                $"Строка {lineNumber}: слово слишком короткое — минимум {CrosswordLimits.MinWordLength} буквы.");
            return false;
        }

        if (answer.Length > CrosswordLimits.MaxWordLength)
        {
            errors.Add(
                $"Строка {lineNumber}: слово слишком длинное — максимум {CrosswordLimits.MaxWordLength} букв.");
            return false;
        }

        if (!seenAnswers.Add(answer))
        {
            errors.Add($"Строка {lineNumber}: слово «{answer}» уже указано.");
            return false;
        }

        return true;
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

        return TrySplitUnspacedTypographicDash(line, out answer, out clue);
    }

    private static bool TrySplitUnspacedTypographicDash(string line, out string answer, out string clue)
    {
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch != '—' && ch != '–')
            {
                continue;
            }

            var left = line[..i];
            var right = line[(i + 1)..];
            if (IsHyphenatedIdentifier(left, right))
            {
                continue;
            }

            answer = left;
            clue = right;
            return true;
        }

        answer = string.Empty;
        clue = string.Empty;
        return false;
    }

    private static bool IsHyphenatedIdentifier(string left, string right)
    {
        if (left.Length == 0 || right.Length == 0)
        {
            return false;
        }

        var joined = CrosswordText.NormalizeAnswer(left + "-" + right);
        if (joined.Contains(' ', StringComparison.Ordinal)
            || joined.Length < CrosswordLimits.MinWordLength
            || joined.Length > CrosswordLimits.MaxWordLength
            || !joined.All(CrosswordText.IsAllowedAnswerChar))
        {
            return false;
        }

        var suffix = CrosswordText.NormalizeAnswer(right);
        return suffix.Length == 1
            || (char.IsAsciiDigit(suffix[0]) && suffix.All(CrosswordText.IsAllowedAnswerChar));
    }

    internal static string NormalizeAnswer(string raw) => CrosswordText.NormalizeAnswer(raw);

    internal static string NormalizeClue(string raw) => CrosswordText.NormalizeClue(raw);
}
