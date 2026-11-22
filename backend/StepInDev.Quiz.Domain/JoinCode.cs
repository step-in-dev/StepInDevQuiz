using System.Security.Cryptography;

namespace StepInDev.Quiz.Domain;

public static class JoinCode
{
    public const int Length = 6;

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
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length != Length)
        {
            return null;
        }

        if (normalized.Any(character => !Alphabet.Contains(character)))
        {
            return null;
        }

        return normalized;
    }

    public static bool IsValid(string? value) => TryNormalize(value) is not null;
}
