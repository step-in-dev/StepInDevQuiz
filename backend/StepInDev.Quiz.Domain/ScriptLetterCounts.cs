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

        var latin = 0;
        var cyrillic = 0;
        var belarusianExclusive = 0;
        var russianExclusive = 0;
        foreach (var ch in UnicodeFormC.Normalize(text))
        {
            if (IsAsciiLatin(ch))
            {
                latin++;
            }
            else if (IsBelarusianOnly(ch))
            {
                cyrillic++;
                belarusianExclusive++;
            }
            else if (IsRussianOnly(ch))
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

    private static bool IsAsciiLatin(char ch) => ch is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');

    private static bool IsBelarusianOnly(char ch) => ch is 'І' or 'і' or 'Ў' or 'ў';

    private static bool IsRussianOnly(char ch) => RussianOnlyLetters.Contains(ch);

    private static bool IsRussianLetter(char ch) => ch is (>= 'А' and <= 'я') or 'Ё' or 'ё';
}
