namespace StepInDev.Quiz.Domain;

/// <summary>
/// Counts Latin and Cyrillic letters after FormC composition, including the
/// Belarusian-only (<c>іў</c>) and Russian-only (<c>ищъ</c>) letters used to
/// tell those languages apart.
/// </summary>
public readonly record struct ScriptLetterCounts(
    int Latin,
    int Cyrillic,
    int BelarusianExclusive,
    int RussianExclusive)
{
    private const string RussianOnlyLetters = "ИиЩщЪъ";

    public bool PrefersBelarusian =>
        BelarusianExclusive > 0 && BelarusianExclusive >= RussianExclusive;

    public static ScriptLetterCounts Count(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return default;
        }

        return CountNormalized(UnicodeFormC.Normalize(text));
    }

    internal static ScriptLetterCounts CountNormalized(string text)
    {
        var latin = 0;
        var cyrillic = 0;
        var belarusianExclusive = 0;
        var russianExclusive = 0;
        foreach (var ch in text)
        {
            if (IsAsciiLatinLetter(ch))
            {
                latin++;
            }
            else if (IsBelarusianOnlyLetter(ch))
            {
                cyrillic++;
                belarusianExclusive++;
            }
            else if (IsRussianOnlyLetter(ch))
            {
                cyrillic++;
                russianExclusive++;
            }
            else if (IsRussianLetter(ch))
            {
                cyrillic++;
            }
        }

        return new ScriptLetterCounts(latin, cyrillic, belarusianExclusive, russianExclusive);
    }

    public ScriptLetterCounts Add(string? text)
    {
        var other = Count(text);
        return new ScriptLetterCounts(
            Latin + other.Latin,
            Cyrillic + other.Cyrillic,
            BelarusianExclusive + other.BelarusianExclusive,
            RussianExclusive + other.RussianExclusive);
    }

    internal static bool IsAsciiLatinLetter(char ch) => ch is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');

    internal static bool IsBelarusianOnlyLetter(char ch) => ch is 'І' or 'і' or 'Ў' or 'ў';

    internal static bool IsRussianOnlyLetter(char ch) => RussianOnlyLetters.Contains(ch);

    internal static bool IsRussianLetter(char ch) => ch is (>= 'А' and <= 'я') or 'Ё' or 'ё';

    internal static bool IsCyrillicLetter(char ch) => IsRussianLetter(ch) || IsBelarusianOnlyLetter(ch);
}
