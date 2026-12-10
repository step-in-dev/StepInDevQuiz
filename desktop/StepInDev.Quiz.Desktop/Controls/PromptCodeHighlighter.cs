namespace StepInDev.Quiz.Desktop.Controls;

internal enum PromptCodeLanguage
{
    None,
    Python,
    Pascal,
}

internal enum PromptCodeTokenKind
{
    Text,
    Keyword,
    String,
    Comment,
}

internal readonly record struct PromptCodeToken(PromptCodeTokenKind Kind, string Text);

/// <summary>
/// Port of the student player's <c>code-highlight.ts</c> so the editor preview colors code the same way.
/// </summary>
internal static class PromptCodeHighlighter
{
    private static readonly HashSet<string> PythonKeywords = new(StringComparer.Ordinal)
    {
        "False", "None", "True", "and", "as", "assert", "async", "await", "break", "class",
        "continue", "def", "del", "elif", "else", "except", "finally", "for", "from", "global",
        "if", "import", "in", "is", "lambda", "nonlocal", "not", "or", "pass", "raise",
        "return", "try", "while", "with", "yield",
    };

    private static readonly HashSet<string> PascalKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "and", "array", "as", "auto", "begin", "boolean", "break", "case", "char", "class",
        "const", "continue", "div", "do", "downto", "else", "end", "exit", "false", "file",
        "for", "foreach", "function", "goto", "if", "in", "integer", "is", "loop", "mod",
        "nil", "not", "of", "or", "procedure", "program", "real", "record", "repeat", "set",
        "shl", "shr", "string", "then", "to", "true", "type", "unit", "until", "uses",
        "var", "while", "with", "xor",
    };

    private static readonly string[] PythonTwoCharPrefixes = ["fr", "rf", "br", "rb"];

    public static PromptCodeLanguage ResolveLanguage(string? tag) =>
        tag?.ToLowerInvariant() switch
        {
            "python" or "py" => PromptCodeLanguage.Python,
            "pascal" or "pas" or "pascalabc" => PromptCodeLanguage.Pascal,
            _ => PromptCodeLanguage.None,
        };

    public static IReadOnlyList<PromptCodeToken> Tokenize(string source, PromptCodeLanguage language)
    {
        if (language == PromptCodeLanguage.None)
        {
            return source.Length == 0 ? [] : [new PromptCodeToken(PromptCodeTokenKind.Text, source)];
        }

        var tokens = new List<PromptCodeToken>();
        var textStart = -1;
        var index = 0;

        void FlushText(int end)
        {
            if (textStart >= 0 && end > textStart)
            {
                tokens.Add(new PromptCodeToken(PromptCodeTokenKind.Text, source[textStart..end]));
            }

            textStart = -1;
        }

        void Emit(PromptCodeTokenKind kind, int start, int end)
        {
            FlushText(start);
            tokens.Add(new PromptCodeToken(kind, source[start..end]));
        }

        while (index < source.Length)
        {
            var special = language == PromptCodeLanguage.Python
                ? ScanPythonSpecial(source, index)
                : ScanPascalSpecial(source, index);
            if (special is { } found && found.End > index)
            {
                Emit(found.Kind, index, found.End);
                index = found.End;
                continue;
            }

            var end = ScanWord(source, index);
            if (end > index && IsIdentStart(source[index]) && IsKeyword(source[index..end], language))
            {
                Emit(PromptCodeTokenKind.Keyword, index, end);
                index = end;
                continue;
            }

            if (textStart < 0)
            {
                textStart = index;
            }

            index = Math.Max(end, index + 1);
        }

        FlushText(source.Length);
        return tokens;
    }

    public static IReadOnlyList<IReadOnlyList<PromptCodeToken>> TokenizeByLine(string source, PromptCodeLanguage language)
    {
        var lines = new List<List<PromptCodeToken>> { new() };
        foreach (var token in Tokenize(source, language))
        {
            var parts = token.Text.Split('\n');
            for (var part = 0; part < parts.Length; part++)
            {
                if (part > 0)
                {
                    lines.Add([]);
                }

                if (parts[part].Length > 0)
                {
                    lines[^1].Add(token with { Text = parts[part] });
                }
            }
        }

        return lines;
    }

    private static bool IsKeyword(string word, PromptCodeLanguage language) =>
        language == PromptCodeLanguage.Python ? PythonKeywords.Contains(word) : PascalKeywords.Contains(word);

    private static (PromptCodeTokenKind Kind, int End)? ScanPythonSpecial(string source, int index)
    {
        if (source[index] == '#')
        {
            return (PromptCodeTokenKind.Comment, ScanToLineEnd(source, index + 1));
        }

        return ScanPythonString(source, index) is { } end ? (PromptCodeTokenKind.String, end) : null;
    }

    private static (PromptCodeTokenKind Kind, int End)? ScanPascalSpecial(string source, int index)
    {
        if (string.CompareOrdinal(source, index, "//", 0, 2) == 0)
        {
            return (PromptCodeTokenKind.Comment, ScanToLineEnd(source, index + 2));
        }

        if (source[index] == '{')
        {
            var close = source.IndexOf('}', index + 1);
            return (PromptCodeTokenKind.Comment, close < 0 ? source.Length : close + 1);
        }

        if (string.CompareOrdinal(source, index, "(*", 0, 2) == 0)
        {
            var close = source.IndexOf("*)", index + 2, StringComparison.Ordinal);
            return (PromptCodeTokenKind.Comment, close < 0 ? source.Length : close + 2);
        }

        return source[index] == '\'' ? (PromptCodeTokenKind.String, ScanPascalString(source, index)) : null;
    }

    private static int? ScanPythonString(string source, int index)
    {
        var prefixLength = ResolvePythonStringPrefixLength(source, index);
        var quoteIndex = index + prefixLength;
        if (!IsQuoteAt(source, quoteIndex))
        {
            return null;
        }

        var quote = source[quoteIndex];
        var tripleQuote = new string(quote, 3);
        var triple = string.CompareOrdinal(source, quoteIndex, tripleQuote, 0, 3) == 0;
        var delimiterLength = triple ? 3 : 1;
        var cursor = quoteIndex + delimiterLength;
        while (cursor < source.Length)
        {
            var character = source[cursor];
            if (character == '\\')
            {
                cursor += 2;
                continue;
            }

            if (!triple && character == '\n')
            {
                return cursor;
            }

            if (IsPythonStringEnd(source, cursor, quote, tripleQuote, triple))
            {
                return cursor + delimiterLength;
            }

            cursor += 1;
        }

        return source.Length;
    }

    private static int ResolvePythonStringPrefixLength(string source, int index)
    {
        if (index > 0 && IsIdentPart(source[index - 1]))
        {
            return 0;
        }

        var two = index + 2 <= source.Length ? source.Substring(index, 2).ToLowerInvariant() : string.Empty;
        if (PythonTwoCharPrefixes.Contains(two) && IsQuoteAt(source, index + 2))
        {
            return 2;
        }

        if ("frbuFRBU".Contains(source[index]) && IsQuoteAt(source, index + 1))
        {
            return 1;
        }

        return 0;
    }

    private static bool IsPythonStringEnd(string source, int cursor, char quote, string tripleQuote, bool triple) =>
        triple ? string.CompareOrdinal(source, cursor, tripleQuote, 0, 3) == 0 : source[cursor] == quote;

    private static int ScanPascalString(string source, int index)
    {
        var cursor = index + 1;
        while (cursor < source.Length)
        {
            var character = source[cursor];
            if (character == '\n')
            {
                return cursor;
            }

            if (character == '\'')
            {
                if (cursor + 1 < source.Length && source[cursor + 1] == '\'')
                {
                    cursor += 2;
                    continue;
                }

                return cursor + 1;
            }

            cursor += 1;
        }

        return source.Length;
    }

    private static int ScanToLineEnd(string source, int start)
    {
        var newline = source.IndexOf('\n', start);
        return newline < 0 ? source.Length : newline;
    }

    /// <summary>End of an identifier or number starting at <paramref name="index"/>, or <paramref name="index"/>.</summary>
    private static int ScanWord(string source, int index)
    {
        if (!IsIdentStart(source[index]) && !char.IsAsciiDigit(source[index]))
        {
            return index;
        }

        var cursor = index + 1;
        while (cursor < source.Length && IsIdentPart(source[cursor]))
        {
            cursor += 1;
        }

        return cursor;
    }

    private static bool IsQuoteAt(string source, int index) =>
        index < source.Length && source[index] is '"' or '\'';

    private static bool IsIdentStart(char character) => char.IsAsciiLetter(character) || character == '_';

    private static bool IsIdentPart(char character) => IsIdentStart(character) || char.IsAsciiDigit(character);
}
