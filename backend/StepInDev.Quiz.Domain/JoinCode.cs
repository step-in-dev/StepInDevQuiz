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
        TryNormalizeInRange(value, BuiltInLength, Length);

    public static string? TryNormalizeUserCode(string? value) =>
        TryNormalizeInRange(value, Length, Length);

    public static string? TryNormalizeBuiltInCode(string? value) =>
        TryNormalizeInRange(value, BuiltInLength, BuiltInLength);

    public static bool IsValid(string? value) => TryNormalize(value) is not null;

    public static bool IsUserCode(string? value) => TryNormalizeUserCode(value) is not null;

    public static bool IsBuiltInCode(string? value) => TryNormalizeBuiltInCode(value) is not null;

    private static string? TryNormalizeInRange(string? value, int minLength, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length < minLength || normalized.Length > maxLength)
        {
            return null;
        }

        return normalized.All(Alphabet.Contains) ? normalized : null;
    }
}
