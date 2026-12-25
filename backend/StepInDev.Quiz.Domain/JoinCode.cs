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

    public static string? TryNormalize(string? value) =>
        TryNormalizeUserCode(value) ?? TryNormalizeBuiltInCode(value);

    public static string? TryNormalizeUserCode(string? value) =>
        TryNormalizeWithLength(value, Length);

    public static string? TryNormalizeBuiltInCode(string? value) =>
        TryNormalizeWithLength(value, BuiltInLength);

    public static bool IsValid(string? value) => TryNormalize(value) is not null;

    public static bool IsUserCode(string? value) => TryNormalizeUserCode(value) is not null;

    public static bool IsBuiltInCode(string? value) => TryNormalizeBuiltInCode(value) is not null;

    private static string? TryNormalizeWithLength(string? value, int expectedLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length != expectedLength)
        {
            return null;
        }

        return normalized.Any(character => !Alphabet.Contains(character))
            ? null
            : normalized;
    }
}
