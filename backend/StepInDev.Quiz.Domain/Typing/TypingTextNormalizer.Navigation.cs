namespace StepInDev.Quiz.Domain.Typing;

public static partial class TypingTextNormalizer
{
    public static int FindNextOffLayoutIndex(
        string? text,
        TypingLanguage language,
        int startIndex,
        bool preferManual = true)
    {
        if (string.IsNullOrEmpty(text))
        {
            return -1;
        }

        var clamped = Math.Clamp(startIndex, 0, text.Length);
        if (clamped > 0 && char.IsSurrogatePair(text, clamped - 1))
        {
            clamped--;
        }

        var match = ScanOffLayout(text, language, clamped, text.Length, preferManual);
        return match >= 0 ? match : ScanOffLayout(text, language, 0, clamped, preferManual);
    }

    private static int ScanOffLayout(
        string text,
        TypingLanguage language,
        int from,
        int to,
        bool preferManual)
    {
        for (var i = from; i < to; i += char.IsSurrogatePair(text, i) ? 2 : 1)
        {
            var isMatch = preferManual
                ? IsManualOffLayoutAt(text, i, language)
                : !IsAllowedOnLayout(text[i], language);
            if (isMatch)
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsManualOffLayoutAt(string text, int index, TypingLanguage language)
    {
        var ch = text[index];
        if (char.IsSurrogate(ch))
        {
            return true;
        }

        if (IsAllowedOnLayout(ch, language) || IsStrippedArtifact(ch))
        {
            return false;
        }

        if (IsCombiningMark(ch) && IsComposedWithPreviousAllowed(text, index, language))
        {
            return false;
        }

        if (IsComposedWithNextAllowed(text, index, language))
        {
            return false;
        }

        return !IsNormalizableChar(ch, language);
    }

    private static bool IsComposedWithPreviousAllowed(string text, int index, TypingLanguage language)
    {
        var prev = PrevNonArtifactIndex(text, index);
        if (prev < 0 || char.IsSurrogate(text[prev]))
        {
            return false;
        }

        var composed = StripArtifactsAndCompose(text.Substring(prev, index - prev + 1));
        return composed.All(ch => IsAllowedOnLayout(ch, language));
    }

    private static bool IsComposedWithNextAllowed(string text, int index, TypingLanguage language)
    {
        var next = NextNonArtifactIndex(text, index);
        if (next < 0 || !IsCombiningMark(text[next]))
        {
            return false;
        }

        var composed = StripArtifactsAndCompose(text.Substring(index, next - index + 1));
        return composed.All(ch => IsAllowedOnLayout(ch, language));
    }

    private static int PrevNonArtifactIndex(string text, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            if (!IsStrippedArtifact(text[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static int NextNonArtifactIndex(string text, int index)
    {
        for (var i = index + 1; i < text.Length; i++)
        {
            if (!IsStrippedArtifact(text[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsNormalizableChar(char ch, TypingLanguage language)
    {
        if (ch == '…')
        {
            return true;
        }

        if (language == TypingLanguage.Ru && IsTypographicSingleQuote(ch))
        {
            return true;
        }

        return MapChar(ch, language) != ch;
    }
}
