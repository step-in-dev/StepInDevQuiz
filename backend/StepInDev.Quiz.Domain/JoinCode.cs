using System.Security.Cryptography;

namespace StepInDev.Quiz.Domain;

public static class JoinCode
{
    public const int Length = 6;
    public const int BuiltInLength = 5;

    // No 0/O/1/I/L — easier to read from a whiteboard.
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    public static string Generate()
    {
        Span<char> chars = stackalloc char[Length];
        for (var index = 0; index < Length; index++)
        {
            chars[index] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return new string(chars);
    }

    public static string? TryNormalize(string? value)
    {
        var normalized = TrimAndUpper(value);
        if (normalized is null || normalized.Length is not (Length or BuiltInLength))
        {
            return null;
        }

        return HasOnlyAlphabetChars(normalized) ? normalized : null;
    }

    public static string? TryNormalizeUserCode(string? value) =>
        TryNormalizeWithLength(value, Length);

    public static string? TryNormalizeBuiltInCode(string? value) =>
        TryNormalizeWithLength(value, BuiltInLength);

    public static bool IsValid(string? value) => TryNormalize(value) is not null;

    public static bool IsUserCode(string? value) => TryNormalizeUserCode(value) is not null;

    public static bool IsBuiltInCode(string? value) => TryNormalizeBuiltInCode(value) is not null;

    private static string? TryNormalizeWithLength(string? value, int expectedLength)
    {
        var normalized = TrimAndUpper(value);
        if (normalized is null || normalized.Length != expectedLength)
        {
            return null;
        }

        return HasOnlyAlphabetChars(normalized) ? normalized : null;
    }

    private static string? TrimAndUpper(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();

    private static bool HasOnlyAlphabetChars(string normalized) =>
        !normalized.Any(character => !Alphabet.Contains(character));
}
