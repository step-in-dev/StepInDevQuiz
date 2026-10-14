namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizDocxDocument(
    string Title,
    IReadOnlyList<QuizDocxQuestionBlock> Questions,
    IReadOnlyList<QuizDocxAnswer> Answers);

public sealed record QuizDocxQuestionBlock(
    int Number,
    IReadOnlyList<string> PromptLines,
    QuizDocxBodyKind BodyKind,
    IReadOnlyList<string> OptionLines,
    IReadOnlyList<string> MatchingTerms,
    IReadOnlyList<string> MatchingMeanings);

public sealed record QuizDocxAnswer(int Number, string Text);

public enum QuizDocxBodyKind
{
    Options = 0,
    OpenBlank = 1,
    MatchingColumns = 2
}

internal static class QuizDocxLetters
{
    // Russian exam-style letters: skip Ё and Й.
    private const string Alphabet = "АБВГДЕЖЗИКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ";

    public static string Label(int index)
    {
        if (index < 0 || index >= Alphabet.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Too many options for letter labels.");
        }

        return Alphabet[index] + ".";
    }

    public static char Letter(int index)
    {
        if (index < 0 || index >= Alphabet.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Too many options for letter labels.");
        }

        return Alphabet[index];
    }
}
