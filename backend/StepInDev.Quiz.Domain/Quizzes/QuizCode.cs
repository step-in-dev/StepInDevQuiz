using System.Security.Cryptography;

namespace StepInDev.Quiz.Domain.Quizzes;

public static class QuizCode
{
    public const int Length = 6;

    // No 0/O/1/I/L — easier to read from a whiteboard.
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    public static string Generate()
    {
        Span<char> chars = stackalloc char[Length];
        Span<byte> bytes = stackalloc byte[Length];
        RandomNumberGenerator.Fill(bytes);
        for (var index = 0; index < Length; index++)
        {
            chars[index] = Alphabet[bytes[index] % Alphabet.Length];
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

        foreach (var character in normalized)
        {
            if (!Alphabet.Contains(character))
            {
                return null;
            }
        }

        return normalized;
    }

    public static bool IsValid(string? value) => TryNormalize(value) is not null;
}
